using Oxbow.Core.Folding;
using Oxbow.Core.Git;
using Oxbow.Core.Merging;
using Oxbow.Core.Ordering;
using Oxbow.Core.Stack;

namespace Oxbow.Core.Tests.Git;

/// <summary>What the rebase behind fold and order does to a repository that is not as Oxbow left it.</summary>
[TestClass]
public sealed class RewriterTests
{
    // Stands in for oxbow as the merge driver. $4 is the file to merge into.
    private static readonly string[] Overwrite = ["sh", "-c", "echo merged > \"$4\"", "sh"];

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void ARebaseTheFoldDidNotStartIsLeftAlone(bool abort)
    {
        using var repository = new TemporaryRepository();
        var git = repository.Git;
        var start = StoppedFold(repository);
        git.Run("rebase", "--abort");
        var newer = repository.Commit("newer", ("newer.txt", "newer"));
        git.TryRun(["rebase", "--interactive", start], new Dictionary<string, string> { ["GIT_SEQUENCE_EDITOR"] = "echo break >" });
        Assert.IsTrue(git.RebaseInProgress());

        var error = Assert.ThrowsExactly<OxbowException>(() =>
        {
            if (abort)
            {
                Fold.Abort(git);
            }
            else
            {
                Fold.Continue(git, []);
            }
        });

        Assert.Contains("no fold in progress", error.Message);
        Assert.IsTrue(git.RebaseInProgress(), "the other rebase is as it was");
        Assert.IsFalse(Fold.InProgress(git));
        git.Run("rebase", "--abort");
        Assert.AreEqual(newer, git.Resolve("HEAD"));
    }

    [TestMethod]
    public void AFoldThatStoppedContinuesAndAborts()
    {
        using var repository = new TemporaryRepository();
        var git = repository.Git;
        StoppedFold(repository);
        Fold.Abort(git);
        Assert.AreEqual("three", File.ReadAllText(Path.Combine(repository.Directory, "a.txt")));

        var start = git.Resolve("HEAD~3");
        Assert.IsNotNull(Fold.Start(git, new FoldOptions(start, [], [], TimeProvider.System)).Stopped);
        repository.Write("a.txt", "one, fixed");
        git.Run("add", "a.txt");
        var next = Fold.Continue(git, []);
        Assert.IsNotNull(next.Stopped, "two conflicts with what one became");
        repository.Write("a.txt", "three");
        git.Run("add", "a.txt");
        Assert.IsTrue(Fold.Continue(git, []).TreeKept);
    }

    [TestMethod]
    public void ARulesFileIsMatchedByItsNameNotAsAPattern()
    {
        using var repository = new TemporaryRepository();
        var start = Clashing(repository, "a[1].json", "a1.json");

        Assert.IsNotNull(Fold.Start(repository.Git, new FoldOptions(start, [MergeRule.Parse("a[1].json=keyed-lines:values=x")], Overwrite, TimeProvider.System)).Stopped);

        CollectionAssert.AreEqual(new[] { "a1.json" }, repository.Git.Paths("diff", "-z", "--name-only", "--diff-filter=U").ToArray());
        Assert.AreEqual("merged\n", File.ReadAllText(Path.Combine(repository.Directory, "a[1].json")));
    }

    [TestMethod]
    public void TheUsersAttributesAreFoundFromTheRootOfTheRepository()
    {
        using var repository = new TemporaryRepository();
        var start = Clashing(repository, "a.json", "notes.txt");
        repository.Write(".git/user-attributes", "notes.txt merge=union\n");
        repository.Git.Run("config", "core.attributesFile", ".git/user-attributes");

        var stopped = Fold.Start(repository.Git, new FoldOptions(start, [MergeRule.Parse("a.json=keyed-lines:values=x")], Overwrite, TimeProvider.System)).Stopped;

        Assert.IsNull(stopped, stopped?.Message);
    }

    [TestMethod]
    public void AnOrderThatChangedTheTreeSaysTheBranchIsBackWhereItWas()
    {
        static string Record(string slug, string needs) => $"---\nslug: {slug}\ntitle: T\nstatus: fork-only\nkind: code\ndepends_on: [{needs}]\n---\n";
        using var repository = new TemporaryRepository();
        var git = repository.Git;
        repository.Commit("start", ("m.json", "start\n"));
        git.Run("branch", "upstream");
        repository.Commit("fork(b_b_b): B", ("m.json", "b\n"), ("changes/b_b_b.md", Record("b_b_b", "a_a_a")));
        var before = repository.Commit("fork(a_a_a): A", ("m.json", "a\n"), ("changes/a_a_a.md", Record("a_a_a", "")));

        var result = Order.Start(git, new OrderOptions(new StackSettings("upstream", "fork"), [MergeRule.Parse("m.json=keyed-lines:values=x")], Overwrite, TimeProvider.System));

        Assert.AreEqual(OrderOutcome.TreeChanged, result.Outcome);
        Assert.AreEqual(before, result.After);
        Assert.AreEqual(before, git.Resolve("HEAD"));
    }

    // A fold that stops at once: the fixup of one conflicts, since it was made on top of two. Returns the base.
    private static string StoppedFold(TemporaryRepository repository)
    {
        var start = Clashing(repository, "a.txt");
        Assert.IsNotNull(Fold.Start(repository.Git, new FoldOptions(start, [], [], TimeProvider.System)).Stopped);
        return start;
    }

    private static string Clashing(TemporaryRepository repository, params string[] files)
    {
        (string, string)[] Each(string text) => [.. files.Select(file => (file, text))];
        var start = repository.Commit("start", Each("start"));
        repository.Commit("one", Each("one"));
        repository.Commit("two", Each("two"));
        repository.Commit("fixup! one", Each("three"));
        return start;
    }
}
