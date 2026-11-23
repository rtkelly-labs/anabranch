using System.Globalization;
using Oxbow.Core.Git;
using Oxbow.Core.Merging;
using Oxbow.Core.Stack;

namespace Oxbow.Core.Ordering;

/// <summary>How to order a stack: which stack, how particular files merge, and the clock that names the backup.</summary>
/// <param name="Settings">The stack: its upstream, prefix and head.</param>
/// <param name="Rules">Files merged by a strategy rather than by lines.</param>
/// <param name="Driver">The command that runs <c>oxbow merge-driver</c>: the running <c>oxbow</c>, as an argument list.</param>
/// <param name="Clock">The time that names the backup ref.</param>
public sealed record OrderOptions(StackSettings Settings, IReadOnlyList<MergeRule> Rules, IReadOnlyList<string> Driver, TimeProvider Clock);

/// <summary>How an order ended.</summary>
public enum OrderOutcome
{
    /// <summary>Something must be fixed first; nothing was rewritten. See <see cref="OrderResult.Blocking"/>.</summary>
    Blocked,

    /// <summary>The changes were already in the derived order; nothing was rewritten.</summary>
    InOrder,

    /// <summary>The changes were replayed in the derived order, and the final tree is unchanged.</summary>
    Ordered,

    /// <summary>The replay stopped, for a conflict; it is resumed with <c>--continue</c> or given up with <c>--abort</c>.</summary>
    Stopped,

    /// <summary>The replay finished with a different final tree, so the branch was put back from the backup.</summary>
    TreeChanged,
}

/// <param name="Outcome">How it ended.</param>
/// <param name="Before">The head before the order.</param>
/// <param name="After">The head after it: <see cref="Before"/> unless it was <see cref="OrderOutcome.Ordered"/>.</param>
/// <param name="Backup">The backup ref written before the rewrite, if there was one.</param>
/// <param name="Blocking">What stopped it starting.</param>
/// <param name="Stop">Where the replay stopped.</param>
/// <param name="Moved">The changes the order moves: those whose place in the stack it changes.</param>
public sealed record OrderResult(
    OrderOutcome Outcome,
    string Before,
    string After,
    string? Backup,
    IReadOnlyList<Finding> Blocking,
    RewriteStop? Stop,
    IReadOnlyList<string> Moved);

/// <summary>
/// Puts the stack's changes in the derived order (<see cref="StackOrder"/>), on the same base: an interactive
/// rebase whose todo picks each change in turn, with each rule's file merged by its strategy. <see cref="Rewriter"/>
/// runs the rebase.
/// </summary>
/// <remarks>
/// It refuses to start while anything but the order is wrong: a fixup must be folded first, and every other
/// problem <c>oxbow check</c> finds must be fixed. The stack is saved to <c>refs/oxbow/backup/&lt;time&gt;</c>
/// before it is rewritten. A reorder rearranges history without changing its result, so when the final tree
/// differs the branch is put back from the backup. Its state is kept under <c>.git/oxbow/order</c>.
/// </remarks>
public static class Order
{
    private const string Name = "order";

    public static OrderResult Start(GitRepository git, OrderOptions options)
    {
        ArgumentNullException.ThrowIfNull(git);
        ArgumentNullException.ThrowIfNull(options);
        var rewriter = new Rewriter(git, Name);
        rewriter.EnsureCanStart();

        var snapshot = StackSnapshot.Load(new GitStackSource(git), options.Settings);
        var before = git.Resolve("HEAD");
        if (snapshot.Head != before)
        {
            throw new OxbowException("order rewrites the checked-out branch: --head must be HEAD");
        }

        var plan = OrderPlan.For(snapshot);
        if (plan.Blocking.Count > 0)
        {
            return new OrderResult(OrderOutcome.Blocked, before, before, null, plan.Blocking, null, []);
        }

        if (plan.InOrder)
        {
            return new OrderResult(OrderOutcome.InOrder, before, before, null, [], null, []);
        }

        var backup = Backup(git, before, options.Clock);
        var moved = plan.Moved(snapshot);
        rewriter.Save([before, backup, string.Join(' ', moved), .. options.Rules.Select(rule => rule.ToString())]);
        var rebase = rewriter.Rebase(
            Drivers(options.Rules),
            options.Driver,
            plan.Picks.Select(commit => $"pick {commit.Sha}"),
            snapshot.Base);
        return Finish(git, rewriter, before, backup, moved, rebase);
    }

    /// <summary>Resumes an order that stopped, once its conflict is resolved and added.</summary>
    public static OrderResult Continue(GitRepository git, IReadOnlyList<string> driver)
    {
        ArgumentNullException.ThrowIfNull(git);
        var rewriter = new Rewriter(git, Name);
        var state = rewriter.Load();
        var (before, backup) = (state[0], state[1]);
        var moved = state[2].Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var rules = state.Skip(3).Select(MergeRule.Parse).ToList();
        return Finish(git, rewriter, before, backup, moved, rewriter.Continue(Drivers(rules), driver));
    }

    /// <summary>Gives up an order and puts the branch back where it was.</summary>
    public static void Abort(GitRepository git) => new Rewriter(git, Name).Abort();

    public static bool InProgress(GitRepository git) => new Rewriter(git, Name).InProgress();

    /// <summary>The name of the backup ref for a time: <c>refs/oxbow/backup/yyyyMMddTHHmmssZ</c>, in UTC.</summary>
    public static string BackupRef(DateTimeOffset time) =>
        "refs/oxbow/backup/" + time.UtcDateTime.ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture);

    // Creates the backup ref; refuses, rather than overwrites, one that already exists.
    private static string Backup(GitRepository git, string head, TimeProvider clock)
    {
        var name = BackupRef(clock.GetUtcNow());
        var created = git.TryRun("update-ref", "-m", "oxbow order: backup", name, head, "");
        if (created.ExitCode != 0)
        {
            throw new OxbowException($"cannot write the backup {name}: {created.Error.Trim()}");
        }

        return name;
    }

    private static List<DriverRule> Drivers(IEnumerable<MergeRule> rules) =>
        [.. rules.Select(rule => new DriverRule(rule.Path, rule.Strategy))];

    private static OrderResult Finish(
        GitRepository git,
        Rewriter rewriter,
        string before,
        string backup,
        IReadOnlyList<string> moved,
        GitResult rebase)
    {
        if (rewriter.Stopped(rebase))
        {
            return new OrderResult(OrderOutcome.Stopped, before, before, backup, [], rewriter.DescribeStop(rebase), moved);
        }

        rewriter.Clear();
        var after = git.Resolve("HEAD");
        if (git.Tree(before) == git.Tree(after))
        {
            return new OrderResult(OrderOutcome.Ordered, before, after, backup, [], null, moved);
        }

        // The working tree is clean after a finished rebase, so --keep moves the branch and the files back safely.
        git.Run("reset", "--keep", backup);
        return new OrderResult(OrderOutcome.TreeChanged, before, after, backup, [], null, moved);
    }
}
