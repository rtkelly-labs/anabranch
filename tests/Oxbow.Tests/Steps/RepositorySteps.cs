using System.Diagnostics;
using Reqnroll;

namespace Oxbow.Tests.Steps;

/// <summary>A throwaway git repository a scenario builds commit by commit; <c>{repo}</c> in a command names it.</summary>
public sealed class ScenarioRepository : IDisposable
{
    public string Directory { get; } = Path.Combine(Path.GetTempPath(), "oxbow-tests", Guid.NewGuid().ToString("N"));

    public Dictionary<string, string> Commits { get; } = new(StringComparer.Ordinal);

    public string Git(params string[] args)
    {
#pragma warning disable RS0030 // Today's exception: the harness should run git through GitRepository with this environment.
        var start = new ProcessStartInfo("git")
        {
            WorkingDirectory = Directory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        foreach (var arg in args)
        {
            start.ArgumentList.Add(arg);
        }

        // Isolated from the machine's git configuration, with a fixed author.
        start.Environment["GIT_CONFIG_GLOBAL"] = "/dev/null";
        start.Environment["GIT_CONFIG_NOSYSTEM"] = "1";
        start.Environment["GIT_AUTHOR_NAME"] = start.Environment["GIT_COMMITTER_NAME"] = "Oxbow Tests";
        start.Environment["GIT_AUTHOR_EMAIL"] = start.Environment["GIT_COMMITTER_EMAIL"] = "tests@oxbow.invalid";
        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        process.WaitForExit();
        Assert.AreEqual(0, process.ExitCode, $"git {string.Join(' ', args)}: {error.Result}");
        return output.Result.Trim();
#pragma warning restore RS0030
    }

    public string Expand(string text) => text.Replace("{repo}", Directory, StringComparison.Ordinal);

    public void Dispose()
    {
        if (System.IO.Directory.Exists(Directory))
        {
            foreach (var file in System.IO.Directory.EnumerateFiles(Directory, "*", SearchOption.AllDirectories))
            {
                File.SetAttributes(file, FileAttributes.Normal);
            }

            System.IO.Directory.Delete(Directory, recursive: true);
        }
    }
}

[Binding]
public sealed class RepositorySteps(ScenarioRepository repo)
{
    private const string Manifest = "manifest.json";

    [Given("a repository whose manifest has the entries {string}")]
    public void GivenARepository(string entries)
    {
        System.IO.Directory.CreateDirectory(repo.Directory);
        repo.Git("init", "--quiet", "--initial-branch=main");
        repo.Git("config", "user.name", "Oxbow Tests");
        repo.Git("config", "user.email", "tests@oxbow.invalid");
        Commit("base", entries);
        repo.Git("tag", "base");
    }

    [Given("a change {string} that sets the entries to {string}")]
    public void GivenAChange(string subject, string entries) => Commit(subject, entries);

    [When("I resolve the manifest as {string}")]
    public void WhenIResolveTheManifestAs(string entries)
    {
        File.WriteAllText(Path.Combine(repo.Directory, Manifest), Render(entries));
        repo.Git("add", Manifest);
    }

    [Then("the log above {string} is {string}")]
    public void ThenTheLogIs(string commit, string subjects) =>
        Assert.AreEqual(subjects, string.Join(" | ", repo.Git("log", "--reverse", "--format=%s", $"{repo.Commits[commit]}..HEAD").Split('\n')));

    [Then("at {string} the entries are {string}")]
    public void ThenAtTheEntriesAre(string subject, string entries)
    {
        var commit = repo.Git("log", "--format=%H", "--grep", "^" + subject + "$", "HEAD");
        Assert.AreEqual(Render(entries), repo.Git("show", $"{commit}:{Manifest}") + "\n");
    }

    [Then("the final manifest is unchanged")]
    public void ThenTheFinalManifestIsUnchanged() =>
        Assert.AreEqual(repo.Git("rev-parse", "ORIG_HEAD^{tree}"), repo.Git("rev-parse", "HEAD^{tree}"));

    private void Commit(string subject, string entries)
    {
        File.WriteAllText(Path.Combine(repo.Directory, Manifest), Render(entries));
        repo.Git("add", Manifest);
        repo.Git("commit", "--quiet", "-m", subject);
        repo.Commits[subject] = repo.Git("rev-parse", "HEAD");
    }

    // "M1=a, M2=b" as the manifest: one {"member", "sha256"} object per line.
    private static string Render(string entries) =>
        "[\n" + string.Join(",\n", entries.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Select(e => e.Split('='))
            .Select(p => $"  {{\"member\": \"{p[0]}\", \"sha256\": \"{p[1]}\"}}")) + "\n]\n";
}
