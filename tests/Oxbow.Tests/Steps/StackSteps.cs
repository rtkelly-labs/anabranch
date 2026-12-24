using Reqnroll;

namespace Oxbow.Tests.Steps;

/// <summary>
/// A fork built for the stack commands: upstream is the branch <c>upstream</c>, with <c>src/upstream.txt</c>, and
/// each change is one commit with prefix <c>fork</c> that adds its record and a file of its own.
/// </summary>
[Binding]
public sealed class StackSteps(ScenarioRepository repo)
{
    [Given("a fork of upstream")]
    public void GivenAForkOfUpstream()
    {
        repo.Init();
        repo.Write("src/upstream.txt", "upstream\n");
        repo.Commit("upstream: start");
        repo.Git("branch", "upstream");
    }

    [Given("the change {string}")]
    public void GivenTheChange(string slug) => Change(slug, "code", null, $"src/{slug}.txt");

    [Given("the change {string} that depends on {string}")]
    public void GivenTheChangeThatDependsOn(string slug, string dependency) => Change(slug, "code", dependency, $"src/{slug}.txt");

    [Given("the addition {string} that edits {string}")]
    public void GivenTheAdditionThatEdits(string slug, string path) => Change(slug, "addition", null, path);

    [Given("the change {string} that sets {string} to {string}")]
    public void GivenTheChangeThatSets(string slug, string path, string text) => Change(slug, "code", null, path, text);

    [When("I set {string} to {string} and add it")]
    public void WhenISetAndAddIt(string path, string text) => repo.Write(path, text + "\n");

    [Then("a backup of the stack at {string} is kept")]
    public void ThenABackupIsKept(string subject) =>
        Assert.AreEqual(
            repo.Commits[subject],
            repo.Git("for-each-ref", "--format=%(objectname)", "refs/oxbow/backup/"));

    [Then("{int} backups are kept")]
    public void ThenBackupsAreKept(int count) =>
        Assert.HasCount(
            count,
            repo.Git("for-each-ref", "--format=%(refname)", "refs/oxbow/backup/").Split('\n', StringSplitOptions.RemoveEmptyEntries));

    [Given("a fixup of {string}")]
    public void GivenAFixupOf(string slug)
    {
        repo.Write($"src/{slug}.txt", $"{slug}, fixed\n");
        repo.Commit($"fixup! fork({slug}): {Title(slug)}");
    }

    [Given("the branch {string} here")]
    public void GivenTheBranchHere(string name) => repo.Git("branch", name);

    [Given("the record of {string} is added in the commit {string}")]
    public void GivenTheRecordIsAddedInTheCommit(string slug, string subject)
    {
        repo.Write($"changes/{slug}.md", $"---\nslug: {slug}\ntitle: \"{Title(slug)}\"\nstatus: fork-only\nkind: code\n---\n");
        repo.Commit(subject);
    }

    [Given("the file {string} is {string} in the commit {string}")]
    public void GivenTheFileIsInTheCommit(string path, string text, string subject)
    {
        repo.Write(path, text + "\n");
        repo.Commit(subject);
    }

    [When("I run git {string}")]
    public void WhenIRunGit(string arguments) => repo.Git(arguments.Split(' '));

    [Given("a fixup commit {string}")]
    public void GivenAFixupCommit(string subject) => GivenTheCommit(subject);

    [Given("the commit {string}")]
    [When("the commit {string}")]
    public void GivenTheCommit(string subject)
    {
        repo.Write("src/other.txt", subject + "\n");
        repo.Commit(subject);
    }

    private void Change(string slug, string kind, string? dependency, string file, string? text = null)
    {
        repo.Write(
            $"changes/{slug}.md",
            $"---\nslug: {slug}\ntitle: \"{Title(slug)}\"\nstatus: fork-only\nkind: {kind}\n"
            + (dependency is null ? "" : $"depends_on: [{dependency}]\n")
            + "---\n");
        repo.Write(file, $"{text ?? slug}\n");
        repo.Commit($"fork({slug}): {Title(slug)}");
    }

    private static string Title(string slug) => slug.Replace('_', ' ');
}
