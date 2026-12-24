using Oxbow.Core;
using Oxbow.Core.Git;
using Oxbow.Tests.Steps;

namespace Oxbow.Tests.Git;

/// <summary>The stack as GitStackSource reads it from a real repository.</summary>
[TestClass]
public sealed class GitStackSourceTests : IDisposable
{
    private readonly ScenarioRepository repo = new();

    private GitStackSource source = null!;

    [TestInitialize]
    public void CreateRepository()
    {
        repo.Init();
        repo.Write("src/upstream.txt", "upstream\n");
        repo.Commit("upstream");
        repo.Git("branch", "upstream");
        source = new GitStackSource(new GitRepository(repo.Directory));
    }

    public void Dispose() => repo.Dispose();

    [TestMethod]
    public void CommitsComeOldestFirstWithTheirFiles()
    {
        repo.Write("changes/one.md", "one\n");
        repo.Write("src/a b.txt", "a\n");
        repo.Commit("fork(alpha_beta_gamma): one");
        repo.Write("src/upstream.txt", "changed\n");
        repo.Commit("fork(delta_epsilon_zeta): two");

        var commits = source.CommitsBetween(source.MergeBase("HEAD", "upstream"), "HEAD");

        Assert.HasCount(2, commits);
        Assert.AreEqual(repo.Commits["fork(alpha_beta_gamma): one"], commits[0].Sha);
        Assert.AreEqual("fork(alpha_beta_gamma): one", commits[0].Subject);
        CollectionAssert.AreEqual(new[] { "changes/one.md", "src/a b.txt" }, commits[0].Files.ToArray());
        CollectionAssert.AreEqual(new[] { "src/upstream.txt" }, commits[1].Files.ToArray());
    }

    [TestMethod]
    public void ARenameListsBothPaths()
    {
        repo.Git("mv", "src/upstream.txt", "src/moved.txt");
        repo.Commit("fork(alpha_beta_gamma): move");

        var commit = source.CommitsBetween(repo.Commits["upstream"], "HEAD").Single();

        CollectionAssert.AreEquivalent(new[] { "src/moved.txt", "src/upstream.txt" }, commit.Files.ToArray());
    }

    [TestMethod]
    public void MergesAreListedApartFromCommits()
    {
        repo.Git("checkout", "--quiet", "-b", "side");
        repo.Write("side.txt", "side\n");
        repo.Commit("side");
        repo.Git("checkout", "--quiet", "main");
        repo.Write("main.txt", "main\n");
        repo.Commit("main");
        repo.Git("merge", "--quiet", "--no-ff", "-m", "merge", "side");
        var merge = repo.Git("rev-parse", "HEAD");

        var commits = source.CommitsBetween(repo.Commits["upstream"], "HEAD");

        CollectionAssert.AreEqual(new[] { merge }, source.MergesBetween(repo.Commits["upstream"], "HEAD").ToArray());
        CollectionAssert.AreEquivalent(new[] { "side", "main" }, commits.Select(c => c.Subject).ToArray());
    }

    [TestMethod]
    public void FilesUnderReadsOneDirectoryWithItsText()
    {
        repo.Write("changes/alpha_beta_gamma.md", "---\nslug: alpha_beta_gamma\n---\n");
        repo.Write("changes/nested/deeper.md", "deeper\n");
        repo.Write("other/changes.md", "not a record\n");
        repo.Commit("records");

        var files = source.FilesUnder("HEAD", "changes");

        CollectionAssert.AreEquivalent(new[] { "changes/alpha_beta_gamma.md", "changes/nested/deeper.md" }, files.Keys.ToArray());
        Assert.AreEqual("---\nslug: alpha_beta_gamma\n---\n", files["changes/alpha_beta_gamma.md"]);
    }

    [TestMethod]
    public void FilesUnderAMissingDirectoryIsEmpty() => Assert.IsEmpty(source.FilesUnder("HEAD", "changes"));

    [TestMethod]
    public void PathsListsEveryFileAtARevision()
    {
        repo.Write("src/later.txt", "later\n");
        repo.Commit("later");

        Assert.IsTrue(source.Paths("upstream").SetEquals(["src/upstream.txt"]));
        Assert.IsTrue(source.Paths("HEAD").SetEquals(["src/upstream.txt", "src/later.txt"]));
    }

    [TestMethod]
    public void ResolveNamesTheCommitOrRefuses()
    {
        Assert.AreEqual(repo.Commits["upstream"], source.Resolve("upstream"));
        Assert.ThrowsExactly<OxbowException>(() => source.Resolve("no-such-ref"));
    }
}
