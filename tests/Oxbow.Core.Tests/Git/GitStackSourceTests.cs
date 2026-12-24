using Oxbow.Core.Git;

namespace Oxbow.Core.Tests.Git;

[TestClass]
public sealed class GitStackSourceTests
{
    [TestMethod]
    public void PathsAreFromTheRootWhateverTheUsersConfiguration()
    {
        using var repository = new TemporaryRepository();
        var start = repository.Commit("start");
        repository.Commit("one", ("changes/a_b_c.md", "a"), ("sub/café.txt", "b"));
        repository.Commit("empty");
        repository.Git.Run("config", "diff.relative", "true");
        var source = new GitStackSource(new GitRepository(Path.Combine(repository.Directory, "sub")));

        var commits = source.CommitsBetween(start, "HEAD");

        CollectionAssert.AreEqual(new[] { "one", "empty" }, commits.Select(commit => commit.Subject).ToArray());
        CollectionAssert.AreEqual(new[] { "changes/a_b_c.md", "sub/café.txt" }, commits[0].Files.ToArray());
        Assert.IsEmpty(commits[1].Files);
    }

    [TestMethod]
    [OSCondition(ConditionMode.Exclude, OperatingSystems.Windows)] // Windows has no such file names.
    public void ANameGitWouldQuoteIsReadAsItIs()
    {
        string[] names = ["changes/a\"b.md", "changes/c\td.md", "changes/e\nf.md"];
        using var repository = new TemporaryRepository();
        var start = repository.Commit("start");
        repository.Commit("one", [.. names.Select(name => (name, "text of " + name))]);
        var source = new GitStackSource(repository.Git);

        CollectionAssert.AreEquivalent(names, source.CommitsBetween(start, "HEAD").Single().Files.ToArray());
        CollectionAssert.AreEquivalent(names, source.Paths("HEAD").ToArray());
        var files = source.FilesUnder("HEAD", "changes");
        CollectionAssert.AreEquivalent(names, files.Keys.ToArray());
        Assert.IsTrue(files.All(file => file.Value == "text of " + file.Key));
    }
}
