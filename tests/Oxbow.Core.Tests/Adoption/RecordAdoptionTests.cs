using Oxbow.Core.Adoption;
using Oxbow.Core.Tests.Git;

namespace Oxbow.Core.Tests.Adoption;

[TestClass]
public sealed class RecordAdoptionTests
{
    private const string Record = "---\ntitle: T\nstatus: fork-only\nkind: code\n---\n";

    private static AdoptionResult Adopt(TemporaryRepository repository, string map) =>
        RecordAdoption.Run(
            repository.Git,
            new AdoptionOptions("upstream", "lake", "docs/changes", AdoptionMap.Parse(map).Map!, "fork", TimeProvider.System));

    private static TemporaryRepository Start()
    {
        var repository = new TemporaryRepository();
        repository.Commit("start", ("README.md", "readme"));
        repository.Git.Run("branch", "upstream");
        return repository;
    }

    [TestMethod]
    public void RecordsWithTheSameTextKeepTheirOwnSlugsAndGroups()
    {
        using var repository = Start();
        repository.Commit("lake(0001): One", ("docs/changes/0001-one.md", Record));
        repository.Commit("lake(0002): Two", ("docs/changes/0002-two.md", Record));

        var result = Adopt(repository, "0001\tone_one_one\tfirst\n0002\ttwo_two_two\tsecond\n");

        Assert.IsEmpty(result.Findings, string.Join("; ", result.Findings));
        var second = repository.Git.Run("show", "HEAD:changes/two_two_two.md");
        Assert.Contains("slug: two_two_two\n", second);
        Assert.Contains("group: second\n", second);
    }

    [TestMethod]
    [DataRow("changes/one_one_one.md")]
    [DataRow("docs/changes/0001-again.md")]
    public void ARecordThatWouldReplaceAnotherIsRefused(string other)
    {
        using var repository = Start();
        var before = repository.Commit("lake(0001): One", ("docs/changes/0001-one.md", Record), (other, Record + "Another.\n"));

        var error = Assert.ThrowsExactly<OxbowException>(() => Adopt(repository, "0001\tone_one_one\n"));

        Assert.Contains("would become changes/one_one_one.md", error.Message);
        Assert.AreEqual(before, repository.Git.Resolve("HEAD"));
    }

    [TestMethod]
    public void ARecordWhoseNameGitWouldQuoteIsAdopted()
    {
        using var repository = Start();
        repository.Commit("lake(0001): One", ("docs/changes/0001-café.md", Record));

        Adopt(repository, "0001\tone_one_one\n");

        CollectionAssert.AreEquivalent(
            new[] { "README.md", "changes/one_one_one.md" },
            repository.Git.Paths("ls-tree", "-z", "-r", "--name-only", "HEAD").ToArray());
    }
}
