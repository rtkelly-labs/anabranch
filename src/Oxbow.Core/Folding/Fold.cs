using Oxbow.Core.Git;
using Oxbow.Core.Merging;

namespace Oxbow.Core.Folding;

/// <summary>What to fold: the commit the stack sits on, and how particular files merge.</summary>
/// <param name="Onto">The stack's base. Only commits above it are rewritten.</param>
/// <param name="Rules">Files merged by a strategy rather than by lines.</param>
/// <param name="Driver">The command that runs <c>oxbow merge-driver</c>: the running <c>oxbow</c>, as an argument list.</param>
public sealed record FoldOptions(string Onto, IReadOnlyList<MergeRule> Rules, IReadOnlyList<string> Driver);

public sealed record FoldResult(string Before, string After, int Folded, int Left, bool TreeKept, RewriteStop? Stopped);

/// <summary>
/// Folds the stack's <c>fixup!</c>, <c>squash!</c> and <c>amend!</c> commits into the commits they name, on the
/// same base: an interactive rebase that follows <see cref="FoldPlan"/>, with each rule's file merged by its
/// strategy (a git merge driver that runs <c>oxbow merge-driver</c>) instead of by lines. <see cref="Rewriter"/>
/// runs the rebase.
/// </summary>
/// <remarks>
/// A fold rearranges history without changing its result, so the stack's final tree must come out identical;
/// <see cref="FoldResult.TreeKept"/> says whether it did. Its state is kept under <c>.git/oxbow/fold</c>, and it
/// is resumed with <see cref="Continue"/>.
/// </remarks>
public static class Fold
{
    private const string Name = "fold";

    public static FoldResult Start(GitRepository git, FoldOptions options)
    {
        var rewriter = new Rewriter(git, Name);
        rewriter.EnsureCanStart();

        var onto = git.Resolve(options.Onto);
        var before = git.Resolve("HEAD");
        if (git.TryRun("merge-base", "--is-ancestor", onto, before).ExitCode != 0)
        {
            throw new OxbowException($"{options.Onto} is not below HEAD: a fold keeps the stack's base");
        }

        // Oldest first, without merges: a rebase leaves them out too.
        var commits = git.Lines("log", "--reverse", "--no-merges", "--format=%H%x1f%s", $"{onto}..{before}")
            .Select(line => line.Split('\x1f', 2))
            .Select(parts => (Sha: parts[0], Subject: parts[1]))
            .ToList();

        rewriter.Save([before, onto, .. options.Rules.Select(r => r.ToString())]);
        var rebase = rewriter.Rebase(Drivers(options.Rules), options.Driver, FoldPlan.Todo(commits), onto, keepEmpty: false);
        return Finish(git, rewriter, before, onto, rebase);
    }

    /// <summary>Resumes a fold that stopped, once its conflict is resolved and added.</summary>
    public static FoldResult Continue(GitRepository git, IReadOnlyList<string> driver)
    {
        var rewriter = new Rewriter(git, Name);
        var state = rewriter.Load();
        var (before, onto) = (state[0], state[1]);
        var rules = state.Skip(2).Select(MergeRule.Parse).ToList();
        return Finish(git, rewriter, before, onto, rewriter.Continue(Drivers(rules), driver));
    }

    /// <summary>Gives up a fold and puts the branch back where it was.</summary>
    public static void Abort(GitRepository git) => new Rewriter(git, Name).Abort();

    public static bool InProgress(GitRepository git) => new Rewriter(git, Name).InProgress();

    /// <summary>The fixups above a base: commits whose subject asks to be folded into another.</summary>
    public static int Fixups(GitRepository git, string onto, string head) =>
        git.Lines("log", "--format=%s", $"{onto}..{head}")
            .Count(FoldPlan.IsFixup);

    private static List<DriverRule> Drivers(IEnumerable<MergeRule> rules) =>
        [.. rules.Select(rule => new DriverRule(rule.Path, rule.Strategy))];

    private static FoldResult Finish(GitRepository git, Rewriter rewriter, string before, string onto, GitResult rebase)
    {
        var folded = Fixups(git, onto, before);
        if (rewriter.Stopped(rebase))
        {
            return new FoldResult(before, before, folded, folded, false, rewriter.DescribeStop(rebase));
        }

        rewriter.Clear();
        var after = git.Resolve("HEAD");
        var left = Fixups(git, onto, after);
        return new FoldResult(before, after, folded - left, left, git.Tree(before) == git.Tree(after), null);
    }
}
