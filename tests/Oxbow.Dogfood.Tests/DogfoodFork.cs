using System.Text.Json;
using Oxbow.Core.Git;

namespace Oxbow.Dogfood.Tests;

/// <summary>A real fork whose history Oxbow is run on: <c>Forks/&lt;name&gt;/fork.json</c>.</summary>
/// <param name="Name">The fork's name, which names its directory here and its environment variable.</param>
/// <param name="Url">Where its history is fetched from.</param>
/// <param name="Prefix">The word that starts each change's subject.</param>
/// <param name="Base">Upstream's commit, which the stack sits on.</param>
/// <param name="Merge">The fork's merge rules, as <c>--merge</c> takes them.</param>
/// <param name="Numbered">The stack as Lake.Stack kept it, before adoption; null when the fork never had one.</param>
/// <param name="Stack">The stack as Oxbow keeps it.</param>
public sealed record ForkFixture(
    string Name,
    Uri Url,
    string Prefix,
    string Base,
    IReadOnlyList<string> Merge,
    NumberedFixture? Numbered,
    StackFixture Stack);

/// <param name="Head">The numbered stack's head.</param>
/// <param name="FromDir">Where its records are.</param>
/// <param name="Changes">How many changes it has.</param>
/// <param name="Fixups">How many fixups wait to be folded.</param>
public sealed record NumberedFixture(string Head, string FromDir, int Changes, int Fixups);

/// <param name="Head">The stack's head: a commit <c>oxbow check</c> passes.</param>
/// <param name="Changes">How many changes it has.</param>
/// <param name="CodeChanges">How many of them <c>oxbow verify --list</c> names.</param>
/// <param name="Probe">A change and a text only its code has: a test command that costs nothing.</param>
/// <param name="Proof">A change and the fork's real test command, for the slow run.</param>
public sealed record StackFixture(string Head, int Changes, int CodeChanges, Probe Probe, Proof Proof);

public sealed record Probe(string Change, string Tests, string File, string Text);

public sealed record Proof(string Change, string Tests, IReadOnlyList<string> Command);

/// <summary>
/// Fetches a fork's pinned commits once, and hands each test a repository of its own on one of them.
/// </summary>
/// <remarks>
/// The history comes from <c>OXBOW_DOGFOOD_&lt;NAME&gt;</c> when it is set (a local clone, so nothing is
/// downloaded), otherwise from the fixture's URL. With <c>OXBOW_DOGFOOD</c> unset the suite is inconclusive when
/// the history cannot be had, so an offline <c>dotnet test</c> still passes; CI sets <c>OXBOW_DOGFOOD=required</c>,
/// which makes that a failure. <c>OXBOW_DOGFOOD=off</c> skips the suite.
/// </remarks>
public static class DogfoodFork
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private static readonly Lock Gate = new();

    private static readonly Dictionary<string, string> Fetched = new(StringComparer.Ordinal);

    private static readonly string Root = Path.Combine(Path.GetTempPath(), "oxbow-dogfood", Guid.NewGuid().ToString("N")[..8]);

    public static string FixtureDirectory(string name) => Path.Combine(AppContext.BaseDirectory, "Forks", name);

    public static ForkFixture Load(string name) =>
        JsonSerializer.Deserialize<ForkFixture>(File.ReadAllText(Path.Combine(FixtureDirectory(name), "fork.json")), Json)
        ?? throw new InvalidOperationException($"{name}/fork.json is empty");

    /// <summary>A new repository with the fork's history, on a branch <c>stack</c> at <paramref name="head"/>.</summary>
    public static DogfoodRepository At(ForkFixture fork, string head)
    {
        ArgumentNullException.ThrowIfNull(fork);
        var mode = Environment.GetEnvironmentVariable("OXBOW_DOGFOOD") ?? "";
        if (mode == "off")
        {
            Assert.Inconclusive("OXBOW_DOGFOOD=off");
        }

        string source;
        try
        {
            source = Fetch(fork);
        }
        catch (InvalidOperationException e) when (mode != "required")
        {
            Assert.Inconclusive($"{fork.Name}: its history is not available ({e.Message}). Set OXBOW_DOGFOOD_{Variable(fork.Name)} to a clone.");
            throw;
        }

        var directory = Path.Combine(Root, fork.Name + "-" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(directory);
        var repository = new DogfoodRepository(directory, fork);
        repository.Git("init", "--quiet", "--initial-branch=scratch");

        // Borrow the fetched objects instead of copying them.
        File.WriteAllText(Path.Combine(directory, ".git", "objects", "info", "alternates"), Path.Combine(source, "objects") + "\n");
        repository.Git("config", "user.name", "Oxbow Dogfood");
        repository.Git("config", "user.email", "dogfood@oxbow.invalid");
        repository.Git("checkout", "--quiet", "-B", "stack", head);
        return repository;
    }

    private static string Variable(string name) => name.ToUpperInvariant().Replace('-', '_');

    // A bare repository holding the pinned commits, fetched once for the run.
    private static string Fetch(ForkFixture fork)
    {
        lock (Gate)
        {
            if (Fetched.TryGetValue(fork.Name, out var done))
            {
                return done;
            }

            var from = Environment.GetEnvironmentVariable("OXBOW_DOGFOOD_" + Variable(fork.Name)) is { Length: > 0 } local ? local : fork.Url.ToString();
            var bare = Path.Combine(Root, fork.Name + ".git");
            Directory.CreateDirectory(bare);
            var git = new GitRepository(bare);
            git.Run("init", "--quiet", "--bare");
            string[] commits = [fork.Base, fork.Stack.Head, .. fork.Numbered is { } numbered ? new[] { numbered.Head } : []];
            var fetch = git.TryRun(["fetch", "--quiet", "--no-tags", from, .. commits]);
            if (fetch.ExitCode != 0)
            {
                throw new InvalidOperationException($"git fetch {from}: {fetch.Error.Trim()}");
            }

            return Fetched[fork.Name] = bare;
        }
    }

    /// <summary>Removes everything the run fetched and made.</summary>
    public static void Cleanup()
    {
        if (!Directory.Exists(Root))
        {
            return;
        }

        foreach (var file in Directory.EnumerateFiles(Root, "*", SearchOption.AllDirectories))
        {
            File.SetAttributes(file, FileAttributes.Normal);
        }

        Directory.Delete(Root, recursive: true);
    }
}

/// <summary>One test's repository of a real fork, and the <c>oxbow</c> command run in it.</summary>
public sealed class DogfoodRepository(string directory, ForkFixture fork)
{
    public string Directory { get; } = directory;

    public ForkFixture Fork { get; } = fork;

    /// <summary>The options that name the stack: <c>--repo --upstream --prefix</c>.</summary>
    public IReadOnlyList<string> StackOptions => ["--repo", Directory, "--upstream", Fork.Base, "--prefix", Fork.Prefix];

    public IReadOnlyList<string> MergeOptions => [.. Fork.Merge.SelectMany(rule => new[] { "--merge", rule })];

    public string Git(params string[] args)
    {
        var result = new GitRepository(Directory).TryRun(args);
        Assert.AreEqual(0, result.ExitCode, $"git {string.Join(' ', args)}: {result.Error}");
        return result.Output.TrimEnd('\n');
    }

    public string[] Lines(params string[] args) => Git(args).Split('\n', StringSplitOptions.RemoveEmptyEntries);

    public string Head => Git("rev-parse", "HEAD");

    public string Tree(string revision) => Git("rev-parse", revision + "^{tree}");

    /// <summary>The subjects above the base, oldest first.</summary>
    public string[] Subjects() => Lines("log", "--reverse", "--format=%s", $"{Fork.Base}..HEAD");

    /// <summary>Who wrote each commit above the base and when, by subject: a rewrite must keep them.</summary>
    public Dictionary<string, string> Authors(string head = "HEAD") =>
        Lines("log", "--format=%s%x1f%an <%ae> %aI", $"{Fork.Base}..{head}")
            .Select(line => line.Split('\x1f'))
            .GroupBy(parts => parts[0], StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.Last()[1], StringComparer.Ordinal);

    /// <summary>Runs <c>oxbow</c> in memory, plain, and returns its exit code and what it wrote.</summary>
    public OxbowRun Oxbow(params string[] args)
    {
        Assert.Contains(Directory, args, "the command names this repository");
        using var output = new StringWriter();
        using var error = new StringWriter();
        var terminal = new Terminal(_ => null, OutputRedirected: true, ErrorRedirected: true);
        var exitCode = Cli.Run(args, output, error, terminal);
        return new OxbowRun(exitCode, output.ToString(), error.ToString());
    }
}

public sealed record OxbowRun(int ExitCode, string Output, string Error)
{
    public override string ToString() => $"exit {ExitCode}\n{Output}\n{Error}";
}
