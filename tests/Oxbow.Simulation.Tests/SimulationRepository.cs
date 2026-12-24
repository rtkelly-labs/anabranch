using System.Globalization;
using Oxbow.Core.Git;

namespace Oxbow.Simulation.Tests;

/// <summary>
/// A throwaway repository on a real git whose every commit is reproducible: the machine's git configuration is
/// left out, and each commit takes the next second of a fixed clock, so the same steps give the same hashes.
/// </summary>
public sealed class SimulationRepository : IDisposable
{
    /// <summary>The time every commit a rewrite makes is given, through the process's environment.</summary>
    public const string RewriteTime = "2000-01-01T00:00:00Z";

    private static readonly DateTimeOffset Epoch = new(2001, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private int _clock;

    public string Directory { get; } = Path.Combine(Path.GetTempPath(), "oxbow-simulation", Guid.NewGuid().ToString("N")[..12]);

    public GitResult TryGit(params string[] args)
    {
        var time = Epoch.AddSeconds(_clock).ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);
        return new GitRepository(Directory).TryRun(args, new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["GIT_AUTHOR_DATE"] = time,
            ["GIT_COMMITTER_DATE"] = time,
        });
    }

    public string Git(params string[] args)
    {
        var result = TryGit(args);
        Assert.AreEqual(0, result.ExitCode, $"git {string.Join(' ', args)}: {result.Error}");
        return result.Output.TrimEnd('\n');
    }

    public string[] Lines(params string[] args) => Git(args).Split('\n', StringSplitOptions.RemoveEmptyEntries);

    /// <summary>Clones the fixture, with <paramref name="branch"/> checked out as <c>main</c>.</summary>
    public void Clone(string branch) => Oxbow.Fixture.FixtureProject.Clone(Directory, branch);

    public string Read(string path) => File.ReadAllText(Path.Combine(Directory, path));

    public bool Exists(string path) => File.Exists(Path.Combine(Directory, path));

    public void Write(string path, string text)
    {
        var full = Path.Combine(Directory, path);
        System.IO.Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        File.WriteAllText(full, text);
    }

    /// <summary>Commits everything in the working tree, one second later than the commit before.</summary>
    public void Commit(string subject, string? body = null)
    {
        _clock++;
        Git("add", "--all");
        Git("commit", "--quiet", "--allow-empty", "-m", body is null ? subject : subject + "\n\n" + body);
    }

    public string Head => Git("rev-parse", "HEAD");

    public string Tree(string revision = "HEAD") => Git("rev-parse", revision + "^{tree}");

    public bool RebaseInProgress => new GitRepository(Directory).RebaseInProgress();

    public bool HasState(string rewrite) => File.Exists(Path.Combine(Directory, ".git", "oxbow", rewrite));

    public void Dispose()
    {
        if (!System.IO.Directory.Exists(Directory))
        {
            return;
        }

        foreach (var file in System.IO.Directory.EnumerateFiles(Directory, "*", SearchOption.AllDirectories))
        {
            File.SetAttributes(file, FileAttributes.Normal);
        }

        System.IO.Directory.Delete(Directory, recursive: true);
    }
}
