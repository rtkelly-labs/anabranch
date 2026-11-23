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

    [Given("a fixup of {string}")]
    public void GivenAFixupOf(string slug)
    {
        repo.Write($"src/{slug}.txt", $"{slug}, fixed\n");
        repo.Commit($"fixup! fork({slug}): {Title(slug)}");
    }

    [Given("the commit {string}")]
    public void GivenTheCommit(string subject)
    {
        repo.Write("src/other.txt", subject + "\n");
        repo.Commit(subject);
    }

    private void Change(string slug, string kind, string? dependency, string file)
    {
        repo.Write(
            $"changes/{slug}.md",
            $"---\nslug: {slug}\ntitle: \"{Title(slug)}\"\nstatus: fork-only\nkind: {kind}\n"
            + (dependency is null ? "" : $"depends_on: [{dependency}]\n")
            + "---\n");
        repo.Write(file, $"{slug}\n");
        repo.Commit($"fork({slug}): {Title(slug)}");
    }

    private static string Title(string slug) => slug.Replace('_', ' ');
}
