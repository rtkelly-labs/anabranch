using Oxbow.Core.Git;
using Reqnroll;

namespace Oxbow.Tests.Steps;

/// <summary>A throwaway git repository a scenario builds commit by commit; <c>{repo}</c> in a command names it.</summary>
public sealed class ScenarioRepository : IDisposable
{
    public string Directory { get; } = Path.Combine(Path.GetTempPath(), "oxbow-tests", Guid.NewGuid().ToString("N"));

    public Dictionary<string, string> Commits { get; } = new(StringComparer.Ordinal);

    // Isolated from the machine's git configuration, with a fixed author.
    private static readonly Dictionary<string, string> Isolated = new(StringComparer.Ordinal)
    {
        ["GIT_CONFIG_GLOBAL"] = "/dev/null",
        ["GIT_CONFIG_NOSYSTEM"] = "1",
        ["GIT_AUTHOR_NAME"] = "Oxbow Tests",
        ["GIT_COMMITTER_NAME"] = "Oxbow Tests",
        ["GIT_AUTHOR_EMAIL"] = "tests@oxbow.invalid",
        ["GIT_COMMITTER_EMAIL"] = "tests@oxbow.invalid",
    };

    public string Git(params string[] args)
    {
        var result = new GitRepository(Directory).TryRun(args, Isolated);
        Assert.AreEqual(0, result.ExitCode, $"git {string.Join(' ', args)}: {result.Error}");
        return result.Output.Trim();
    }

    /// <summary>Creates the repository, empty, on <c>main</c>.</summary>
    public void Init()
    {
        System.IO.Directory.CreateDirectory(Directory);
        Git("init", "--quiet", "--initial-branch=main");
        Git("config", "user.name", "Oxbow Tests");
        Git("config", "user.email", "tests@oxbow.invalid");
    }

    /// <summary>Writes a file, creating its directory, and stages it.</summary>
    public void Write(string path, string text)
    {
        var full = Path.Combine(Directory, path);
        System.IO.Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        File.WriteAllText(full, text);
        Git("add", "--", path);
    }

    /// <summary>Commits what is staged and remembers the commit by its subject.</summary>
    public string Commit(string subject)
    {
        Git("commit", "--quiet", "-m", subject);
        return Commits[subject] = Git("rev-parse", "HEAD");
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
        repo.Init();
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
        repo.Write(Manifest, Render(entries));
        repo.Commit(subject);
    }

    // "M1=a, M2=b" as the manifest: one {"member", "sha256"} object per line.
    private static string Render(string entries) =>
        "[\n" + string.Join(",\n", entries.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Select(e => e.Split('='))
            .Select(p => $"  {{\"member\": \"{p[0]}\", \"sha256\": \"{p[1]}\"}}")) + "\n]\n";
}
