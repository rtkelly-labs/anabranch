using System.Reflection;
using System.Text.Json;
using Oxbow.Core.Git;
using Oxbow.Core.Stack;
using Oxbow.Fixture;

namespace Oxbow.Dogfood.Tests;

/// <summary>
/// Oxbow on the fixture project (<see cref="FixtureProject"/>): one small fork, kept as branches under
/// <c>fixture/</c>, that every lane builds on. <c>fixture.json</c> pins each branch's commit and what
/// <c>check</c>, <c>fold</c> and <c>order</c> must make of it; these tests hold Oxbow, and the fixture, to that.
/// </summary>
/// <remarks>
/// To pin again after a deliberate change, run with <c>OXBOW_FIXTURE_PIN</c> set to a file: what was seen is
/// written there, to be read, agreed with, and copied over <c>eng/Fixture/fixture.json</c>.
/// </remarks>
[TestClass]
public sealed class FixtureTests
{
    private const string Upstream = "origin/" + FixtureProject.Upstream;
    private static readonly string[] Merge = ["--merge", FixtureProject.MergeRule];
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };
    private static readonly string Root = Path.Combine(Path.GetTempPath(), "oxbow-fixture-tests", Guid.NewGuid().ToString("N")[..8]);

    public static IEnumerable<object[]> Branches => FixturePins.Load().Branches.Select(branch => new object[] { branch.Name });

    [TestMethod]
    public void TheFixtureIsThePinnedOne()
    {
        var pins = FixturePins.Load();
        var seen = new FixturePins([.. pins.Branches.Select(Observe)]);
        if (Environment.GetEnvironmentVariable("OXBOW_FIXTURE_PIN") is { Length: > 0 } file)
        {
            File.WriteAllText(file, JsonSerializer.Serialize(seen, Json) + "\n");
        }

        CollectionAssert.AreEquivalent(
            pins.Branches.Select(branch => branch.Name).ToList(),
            FixtureProject.Shared.Branches().Keys.ToList(),
            "fixture.json names every branch the fixture has, and no other");
        foreach (var (pin, now) in pins.Branches.Zip(seen.Branches))
        {
            Assert.AreEqual(Line(pin), Line(now), pin.Name);
        }
    }

    [TestMethod]
    public void ThePublishedBranchesAreThePinnedOnes()
    {
        if (Environment.GetEnvironmentVariable("OXBOW_FIXTURE_REMOTE") is not { Length: > 0 } remote)
        {
            Assert.Inconclusive("Set OXBOW_FIXTURE_REMOTE to Oxbow's repository to compare its fixture/* branches with fixture.json.");
            return;
        }

        var published = new GitRepository(FixtureProject.Shared.Directory).Run("ls-remote", remote, "refs/heads/fixture/*")
            .Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(line => line.Split('\t'))
            .Select(parts => $"{parts[1]["refs/heads/".Length..]} {parts[0]}")
            .Order(StringComparer.Ordinal);
        var pinned = FixturePins.Load().Branches.Select(branch => $"{branch.Name} {branch.Commit}").Order(StringComparer.Ordinal);
        Assert.AreEqual(string.Join('\n', pinned), string.Join('\n', published), "a fixture branch is never moved: a changed fixture is pinned and pushed under a new name");
    }

    [TestMethod]
    public void EveryFindingHasItsBranch()
    {
        var pins = FixturePins.Load();
        var codes = typeof(FindingCode).GetFields(BindingFlags.Public | BindingFlags.Static).Select(field => (string)field.GetRawConstantValue()!).ToList();
        foreach (var code in codes.Where(code => code != FindingCode.FixupPending))
        {
            Assert.Contains(code, pins.Branch("fixture/broken/" + code).Findings, $"fixture/broken/{code} is found to be {code}");
            Assert.AreEqual(1, pins.Branch("fixture/broken/" + code).Check, $"{code} is a problem");
        }

        Assert.Contains(FindingCode.FixupPending, pins.Branch(FixtureProject.Pending).Findings);
        Assert.AreEqual(0, pins.Branch(FixtureProject.Pending).Check, "a fixup waiting to be folded is a notice");
        Assert.IsEmpty(pins.Branch(FixtureProject.Stack).Findings);
    }

    [TestMethod]
    [DataRow(FixtureProject.Pending)]
    [DataRow(FixtureProject.Untidy)]
    public void FoldedAndOrderedItIsTheStack(string branch)
    {
        var repo = Clone(branch);
        var before = repo.Authors();

        var fold = repo.Oxbow(["fold", "--plain", "--repo", repo.Directory, "--onto", Upstream, .. Merge]);
        var order = repo.Oxbow(["order", "--plain", "--repo", repo.Directory, "--upstream", Upstream, "--prefix", FixtureProject.Prefix, .. Merge]);

        Assert.AreEqual(0, fold.ExitCode, fold.ToString());
        Assert.AreEqual(0, order.ExitCode, order.ToString());
        Assert.AreEqual(repo.Git("rev-parse", $"origin/{FixtureProject.Stack}^{{tree}}"), repo.Git("rev-parse", "HEAD^{tree}"), "the same files as the stack");
        Assert.AreEqual(
            repo.Git("log", "--format=%s", $"{Upstream}..origin/{FixtureProject.Stack}"),
            repo.Git("log", "--format=%s", $"{Upstream}..HEAD"),
            "the same changes in the same order");
        foreach (var (subject, author) in repo.Authors())
        {
            Assert.AreEqual(before[subject], author, $"{subject} keeps who wrote it, and when");
        }
    }

    [TestMethod]
    public void TheNumberedStackIsAdoptedIntoTheStack()
    {
        var repo = Clone(FixtureProject.Numbered);
        var map = Path.Combine(Root, "map-" + Guid.NewGuid().ToString("N")[..8] + ".tsv");
        File.WriteAllText(map, FixtureProject.Map);

        var adopt = repo.Oxbow(["adopt-records", "--plain", "--repo", repo.Directory, "--upstream", Upstream, "--from-prefix", FixtureProject.Prefix, "--from-dir", "docs/changes", "--map", map]);
        var fold = repo.Oxbow(["fold", "--plain", "--repo", repo.Directory, "--onto", Upstream, .. Merge]);
        var order = repo.Oxbow(["order", "--plain", "--repo", repo.Directory, "--upstream", Upstream, "--prefix", FixtureProject.Prefix, .. Merge]);
        var check = repo.Oxbow(["check", "--plain", "--repo", repo.Directory, "--upstream", Upstream, "--prefix", FixtureProject.Prefix]);

        Assert.AreEqual(0, adopt.ExitCode, adopt.ToString());
        Assert.AreEqual(0, fold.ExitCode, fold.ToString());
        Assert.AreEqual(0, order.ExitCode, order.ToString());
        Assert.AreEqual(0, check.ExitCode, check.ToString());
        var differing = repo.Git("diff", "--name-only", "origin/" + FixtureProject.Stack, "HEAD").Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.IsTrue(differing.All(path => path.StartsWith("changes/", StringComparison.Ordinal)), "only the records' wording differs from the stack: " + string.Join(", ", differing));
        Assert.AreEqual(
            repo.Git("log", "--format=%s", $"{Upstream}..origin/{FixtureProject.Stack}"),
            repo.Git("log", "--format=%s", $"{Upstream}..HEAD"));
    }

    [TestMethod]
    public void AFoldOntoANewerUpstreamIsRefused()
    {
        var repo = Clone(FixtureProject.Pending);
        var head = repo.Head;

        var fold = repo.Oxbow(["fold", "--plain", "--repo", repo.Directory, "--onto", "origin/" + FixtureProject.UpstreamNext, .. Merge]);

        Assert.AreEqual(2, fold.ExitCode, fold.ToString());
        Assert.Contains("a fold keeps the stack's base", fold.Error);
        Assert.AreEqual(head, repo.Head);
        Assert.IsEmpty(repo.Git("for-each-ref", "refs/oxbow/"), "nothing was backed up, because nothing moved");
    }

    [TestMethod]
    [DataRow("fixture/stops/fold", "fold")]
    [DataRow("fixture/stops/order", "order")]
    public void AStoppedRewriteIsAbortedBackToWhereItWas(string branch, string rewrite)
    {
        var repo = Clone(branch);
        var head = repo.Head;
        string[] start = rewrite == "fold"
            ? ["fold", "--plain", "--repo", repo.Directory, "--onto", Upstream, .. Merge]
            : ["order", "--plain", "--repo", repo.Directory, "--upstream", Upstream, "--prefix", FixtureProject.Prefix, .. Merge];

        var stopped = repo.Oxbow(start);
        var again = repo.Oxbow(start);
        var abort = repo.Oxbow([rewrite, "--plain", "--repo", repo.Directory, "--abort"]);

        Assert.AreEqual(3, stopped.ExitCode, stopped.ToString());
        Assert.AreEqual(2, again.ExitCode, "a rewrite cannot start while one is stopped: " + again);
        Assert.AreEqual(0, abort.ExitCode, abort.ToString());
        Assert.AreEqual(head, repo.Head);
        Assert.AreEqual("main", repo.Git("rev-parse", "--abbrev-ref", "HEAD"));
        Assert.IsEmpty(repo.Git("status", "--porcelain"));
    }

    // The repository's own merge driver (git config and .git/info/attributes, as a syntax-aware merge tool is
    // set up) merges the file both rewrites stop on, with and without a merge rule of Oxbow's own. The driver
    // here is a union merge: it orders the two changes, and it merges the fixup wrongly, which a fold refuses.
    [TestMethod]
    [DataRow("fixture/stops/order", "order", false)]
    [DataRow("fixture/stops/order", "order", true)]
    public void ARewriteMergesWithTheRepositorysOwnMergeDriver(string branch, string rewrite, bool withARule)
    {
        var repo = Clone(branch);
        var head = repo.Head;
        var ran = Drive(repo);

        var run = repo.Oxbow(Start(repo, rewrite, withARule));

        Assert.AreEqual(0, run.ExitCode, "without the driver this rewrite stops: " + run);
        Assert.AreNotEqual(head, repo.Head);
        CollectionAssert.Contains(File.ReadAllLines(ran), FixtureProject.Features, "the driver was run");
        Assert.DoesNotContain("<<<<<<<", repo.Git("show", "HEAD:" + FixtureProject.Features));
        Assert.IsEmpty(repo.Git("status", "--porcelain"));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AFoldWhoseMergeDriverChangesTheFilesIsRefused(bool withARule)
    {
        var repo = Clone("fixture/stops/fold");
        var head = repo.Head;
        var ran = Drive(repo);

        var run = repo.Oxbow(Start(repo, "fold", withARule));

        Assert.AreEqual(2, run.ExitCode, run.ToString());
        Assert.Contains("The final tree changed", run.ToString());
        CollectionAssert.Contains(File.ReadAllLines(ran), FixtureProject.Features, "the driver was run");
        Assert.AreEqual(head, repo.Head);
        Assert.AreEqual("main", repo.Git("rev-parse", "--abbrev-ref", "HEAD"));
        Assert.IsEmpty(repo.Git("status", "--porcelain"));
    }

    // A merge driver of the repository's own for the features file, and the file it lists each merged path in.
    private static string Drive(FixtureRepository repo)
    {
        var ran = Path.Combine(repo.Directory, ".git", "driver-ran").Replace('\\', '/');
        repo.Git("config", "merge.fixture.driver", $"echo %P >> '{ran}' && git merge-file --union %A %O %B");
        File.WriteAllText(Path.Combine(repo.Directory, ".git", "info", "attributes"), $"/{FixtureProject.Features} merge=fixture\n");
        return ran;
    }

    private static string[] Start(FixtureRepository repo, string rewrite, bool withARule)
    {
        string[] rule = withARule ? Merge : [];
        return rewrite == "fold"
            ? ["fold", "--plain", "--repo", repo.Directory, "--onto", Upstream, .. rule]
            : ["order", "--plain", "--repo", repo.Directory, "--upstream", Upstream, "--prefix", FixtureProject.Prefix, .. rule];
    }

    [TestMethod]
    [DataRow("fixture/stops/fold", "fold")]
    [DataRow("fixture/stops/order", "order")]
    public void AStoppedRewriteContinuesOnceItsConflictsAreResolved(string branch, string rewrite)
    {
        var repo = Clone(branch);
        var (head, tree) = (repo.Head, repo.Git("rev-parse", "HEAD^{tree}"));
        var wanted = repo.Git("show", "HEAD:" + FixtureProject.Features).Split('\n');
        string[] start = rewrite == "fold"
            ? ["fold", "--plain", "--repo", repo.Directory, "--onto", Upstream, .. Merge]
            : ["order", "--plain", "--repo", repo.Directory, "--upstream", Upstream, "--prefix", FixtureProject.Prefix, .. Merge];

        var run = repo.Oxbow(start);
        Assert.AreEqual(3, run.ExitCode, run.ToString());
        for (var stops = 1; run.ExitCode == 3; stops++)
        {
            Assert.IsLessThan(5, stops, "the rewrite keeps stopping: " + run);

            // The features as they end up, less the lines of the changes not replayed yet.
            var replayed = repo.Git("log", "--format=%s", $"{Upstream}..HEAD") + "\n" + repo.Git("log", "-1", "--format=%s", "REBASE_HEAD");
            var lines = wanted.Where(line => line == "features" || replayed.Contains($"({line.Split(' ')[0]})", StringComparison.Ordinal));
            File.WriteAllText(Path.Combine(repo.Directory, FixtureProject.Features), string.Join('\n', lines) + "\n");
            repo.Git("add", "--all");
            run = repo.Oxbow([rewrite, "--plain", "--repo", repo.Directory, "--continue"]);
        }

        Assert.AreEqual(0, run.ExitCode, run.ToString());
        Assert.AreEqual(tree, repo.Git("rev-parse", "HEAD^{tree}"), "the rewrite ends with the files it started with");
        Assert.AreNotEqual(head, repo.Head);
        Assert.AreEqual(head, repo.Git("for-each-ref", "--format=%(objectname)", "refs/oxbow/backup/"), "where the branch was is backed up");
        var check = repo.Oxbow(["check", "--plain", "--repo", repo.Directory, "--upstream", Upstream, "--prefix", FixtureProject.Prefix]);
        Assert.AreEqual(0, check.ExitCode, check.ToString());
        Assert.DoesNotContain("notice", check.Output);
    }

    [TestMethod]
    [DataRow("count_empty_lines", "empty lines: counted", "src/count.txt", "proven")]
    [DataRow("report_as_json", "format: json", "src/report.txt", "proven")]
    [DataRow("report_heading_test", "the heading is Tally", "tests/heading.txt", "passes")]
    [DataRow("mode_of_numbers", "no such text", "src/median.txt", "fails")]
    public void AChangeIsProvenByATestOfItsCode(string change, string text, string file, string verdict)
    {
        var repo = Clone(FixtureProject.Stack);
        var head = repo.Head;

        var verify = repo.Oxbow(["verify", "--plain", "--repo", repo.Directory, "--upstream", Upstream, "--prefix", FixtureProject.Prefix, "--change", change, "--tests", "tests", "--", "git", "grep", "-q", text, file]);

        Assert.AreEqual(verdict == "fails" ? 1 : 0, verify.ExitCode, verify.ToString());
        Assert.Contains(verdict, verify.Output);
        Assert.AreEqual(head, repo.Head);
        Assert.IsEmpty(repo.Git("status", "--porcelain"));
        Assert.AreEqual("", repo.Git("worktree", "list", "--porcelain").Split("\n\n", StringSplitOptions.RemoveEmptyEntries).Skip(1).FirstOrDefault() ?? "", "no worktree is left behind");
    }

    [ClassCleanup]
    public static void Cleanup()
    {
        FixtureProject.DeleteShared();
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

    // What Oxbow makes of one branch now, each command on a clone of its own.
    private static FixtureBranch Observe(FixtureBranch pin)
    {
        var commit = FixtureProject.Shared.Branches().GetValueOrDefault(pin.Name, "");
        if (pin.Name is FixtureProject.Upstream or FixtureProject.UpstreamNext)
        {
            return pin with { Commit = commit, Check = null, Findings = [], Fold = null, Order = null };
        }

        var repo = Clone(pin.Name);
        var check = repo.Oxbow(["check", "--json", "--repo", repo.Directory, "--upstream", Upstream, "--prefix", FixtureProject.Prefix]);
        using var json = JsonDocument.Parse(check.Output);
        var findings = json.RootElement.GetProperty("findings").EnumerateArray().Select(finding => finding.GetProperty("code").GetString()!).Distinct().Order(StringComparer.Ordinal).ToList();
        var fold = repo.Oxbow(["fold", "--plain", "--repo", repo.Directory, "--onto", Upstream, .. Merge]);
        var order = Clone(pin.Name).Run(repo => repo.Oxbow(["order", "--plain", "--repo", repo.Directory, "--upstream", Upstream, "--prefix", FixtureProject.Prefix, .. Merge]));
        return pin with { Commit = commit, Check = check.ExitCode, Findings = findings, Fold = fold.ExitCode, Order = order.ExitCode };
    }

    private static string Line(FixtureBranch branch) =>
        $"{branch.Commit} check {branch.Check} [{string.Join(", ", branch.Findings)}] fold {branch.Fold} order {branch.Order}";

    private static FixtureRepository Clone(string branch)
    {
        var directory = Path.Combine(Root, Guid.NewGuid().ToString("N")[..12]);
        FixtureProject.Clone(directory, branch);
        return new FixtureRepository(directory);
    }
}

/// <summary>One test's clone of the fixture, and the <c>oxbow</c> command run in it.</summary>
public sealed class FixtureRepository(string directory)
{
    public string Directory { get; } = directory;

    public string Head => Git("rev-parse", "HEAD");

    public string Git(params string[] args)
    {
        var result = new GitRepository(Directory).TryRun(args);
        Assert.AreEqual(0, result.ExitCode, $"git {string.Join(' ', args)}: {result.Error}");
        return result.Output.TrimEnd('\n');
    }

    /// <summary>Who wrote each commit of the stack and when, by the change it belongs to.</summary>
    public Dictionary<string, string> Authors() =>
        Git("log", "--reverse", "--format=%s%x1f%an <%ae> %aI", $"origin/{FixtureProject.Upstream}..HEAD")
            .Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(line => line.Split('\x1f'))
            .Where(parts => !parts[0].Contains("! ", StringComparison.Ordinal))
            .ToDictionary(parts => parts[0], parts => parts[1], StringComparer.Ordinal);

    public OxbowRun Oxbow(params string[] args)
    {
        Assert.Contains(Directory, args, "the command names this repository");
        using var output = new StringWriter();
        using var error = new StringWriter();
        var exitCode = Cli.Run(args, output, error, new Terminal(_ => null, OutputRedirected: true, ErrorRedirected: true));
        return new OxbowRun(exitCode, output.ToString(), error.ToString());
    }

    public T Run<T>(Func<FixtureRepository, T> what)
    {
        ArgumentNullException.ThrowIfNull(what);
        return what(this);
    }
}
