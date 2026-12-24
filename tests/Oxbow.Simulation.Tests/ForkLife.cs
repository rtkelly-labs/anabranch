using System.Text.Json;
using System.Text.RegularExpressions;
using Oxbow.Fixture;

namespace Oxbow.Simulation.Tests;

/// <summary>
/// One simulated life of the fixture's fork (<see cref="FixtureProject"/>), decided entirely by a seed: a random
/// run of what a maintainer and their agents do to it (new changes, fixups as pull requests leave them, commits
/// that are not changes, <c>oxbow</c> commands, conflicts resolved well and badly, rebases aborted behind Oxbow's
/// back, a dirty tree, a hook that refuses). After every step the invariants below are checked. The same seed
/// gives the same steps, the same commits and the same transcript, so a failure is replayed with its seed.
/// </summary>
/// <remarks>
/// The invariants, which hold whatever happened before:
/// <list type="number">
/// <item>An <c>oxbow</c> command exits 0, 1, 2 or 3, and never with a stack trace.</item>
/// <item>A command never changes the stack's result: once no rewrite is in progress, the tree is what it was.</item>
/// <item>Exit code 3 means a rewrite is stopped and can be continued or aborted, and nothing else does.</item>
/// <item>A command that moves the branch leaves a backup of where it was; one that fails leaves it where it was.</item>
/// <item>A rewrite keeps every change, with its subject, author and date; upstream is never touched.</item>
/// <item>A read-only command (<c>check</c>, <c>status</c>, <c>verify --list</c>) changes nothing at all.</item>
/// <item>After a fold nothing foldable is left; after an order <c>check</c> finds nothing out of order, and a second order does nothing.</item>
/// <item>A rewrite that is over leaves no state, a clean working tree, and the branch checked out.</item>
/// </list>
/// </remarks>
public sealed partial class ForkLife : IDisposable
{
    private const string Prefix = FixtureProject.Prefix;
    private const string Manifest = FixtureProject.Manifest;
    private const string Shared = FixtureProject.Features;
    private const string Upstream = "origin/" + FixtureProject.Upstream;
    private static readonly string[] MergeRule = ["--merge", FixtureProject.MergeRule];
    private static readonly string[] Words = ["page", "read", "write", "date", "list", "null", "key", "row"];
    private static readonly string?[] Groups = [null, "alpha", "beta"];

    private readonly Random _random;
    private readonly SimulationRepository _repo = new();
    private readonly List<string> _transcript = [];
    private readonly List<(string Slug, string Subject)> _changes = [];
    private readonly string _upstream;
    private int _nextChange;
    private int _pullRequest = 100;
    private int _step;

    // A rewrite that stopped: which one, and the stack it started from.
    private (string Name, string Head, string Tree)? _stopped;

    public ForkLife(int seed)
    {
        Seed = seed;
        _random = new Random(seed);
        // Every life starts as the fixture's fork: its upstream, and its stack of eight changes.
        _repo.Clone(FixtureProject.Stack);
        _upstream = _repo.Git("rev-parse", Upstream);
        _changes.AddRange(FixtureProject.Changes.Select(change => (change.Slug, change.Subject)));
        for (var i = _random.Next(0, 4); i > 0; i--)
        {
            AddChange();
        }
    }

    public int Seed { get; }

    public IReadOnlyList<string> Transcript => _transcript;

    public void Dispose() => _repo.Dispose();

    /// <summary>Takes one step, chosen by the seed, and checks what must hold after it.</summary>
    public void Step()
    {
        _step++;
        if (_stopped is { } stopped)
        {
            switch (_random.Next(6))
            {
                case 0 or 1: Resolve(stopped, new[] { "well", "well", "theirs", "ours" }[_random.Next(4)]); break;
                case 2: Abort(stopped); break;
                case 3: AbortWithGitThenContinue(stopped); break;
                case 4: StartWhileStopped(stopped); break;
                default: ReadOnly("check"); break;
            }

            return;
        }

        switch (_random.Next(20))
        {
            case 0 or 1: Note("new change", AddChange); break;
            case 2 or 3 or 4: Note("fixup", AddFixup); break;
            case 5: Note("fixup of nothing", AddOrphanFixup); break;
            case 6: Note("commit that is no change", AddStray); break;
            case 7: Note("swap the top two", SwapTop); break;
            case 8 or 9 or 10: Rewrite("fold"); break;
            case 11 or 12 or 13: Rewrite("order"); break;
            case 14: ReadOnly("check"); break;
            case 15: ReadOnly(_random.Next(2) == 0 ? "status" : "verify-list"); break;
            case 16: ResumeNothing(); break;
            case 17: RewriteWithDirtyTree(); break;
            case 18: RewriteThatAHookRefuses(); break;
            default: BadReference(); break;
        }
    }

    // ---- what the maintainer does ----

    private void AddChange()
    {
        var number = _nextChange++;
        var slug = $"c{number}_{Words[_random.Next(Words.Length)]}_{Words[_random.Next(Words.Length)]}";
        var needs = _changes.Where(_ => _random.Next(4) == 0).Select(change => change.Slug).ToList();
        _repo.Write($"src/{slug}.txt", slug + "\n");
        if (_random.Next(10) < 5)
        {
            // A line beside other changes' lines: reordering these conflicts unless the records say which is first.
            var before = _changes.LastOrDefault(change => _repo.Read(Shared).Contains(change.Slug, StringComparison.Ordinal));
            _repo.Write(Shared, _repo.Read(Shared) + slug + "\n");
            if (before.Slug is not null && _random.Next(10) < 6 && !needs.Contains(before.Slug))
            {
                needs.Add(before.Slug);
            }
        }

        if (_random.Next(10) < 3)
        {
            SetManifest([.. ManifestEntries(), (slug, "h1")]);
        }

        var group = Groups[_random.Next(Groups.Length)];
        var subject = $"{Prefix}({slug}): Change {number}";
        _repo.Write(
            $"changes/{slug}.md",
            $"---\nslug: {slug}\ntitle: \"Change {number}\"\nstatus: fork-only\nkind: code\ndepends_on: [{string.Join(", ", needs)}]\n"
            + (group is null ? "" : $"group: {group}\n") + "---\n\nWhy.\n");
        _repo.Commit(subject);
        _changes.Add((slug, subject));
    }

    private void AddFixup()
    {
        var (slug, subject) = _changes[_random.Next(_changes.Count)];
        var entries = ManifestEntries();
        var mine = entries.FindIndex(entry => entry.Member == slug);
        if (mine >= 0 && _random.Next(2) == 0)
        {
            entries[mine] = (slug, "h" + _random.Next(2, 9));
            SetManifest(entries);
        }
        else if (_repo.Read(Shared).Contains(slug + "\n", StringComparison.Ordinal) && _random.Next(2) == 0)
        {
            // Its own line, between other changes' lines: folded back under them, this conflicts by lines.
            _repo.Write(Shared, _repo.Read(Shared).Replace(slug + "\n", slug + " v2\n", StringComparison.Ordinal));
        }
        else
        {
            _repo.Write($"src/{slug}.txt", (_repo.Exists($"src/{slug}.txt") ? _repo.Read($"src/{slug}.txt") : "") + $"fixed at step {_step}\n");
        }

        var verb = _random.Next(5) == 0 ? "squash! " : "fixup! ";
        var number = _random.Next(2) == 0 ? $" (#{_pullRequest++})" : "";
        _repo.Commit(verb + subject + number);
    }

    private void AddOrphanFixup()
    {
        _repo.Write("src/orphan.txt", $"step {_step}\n");
        _repo.Commit($"fixup! {Prefix}(no_such_change): Nothing");
    }

    private void AddStray()
    {
        _repo.Write("src/stray.txt", $"step {_step}\n");
        _repo.Commit("wip: not a change");
    }

    private void SwapTop()
    {
        var commits = _repo.Lines("rev-list", "--max-count=2", $"{_upstream}..HEAD");
        if (commits.Length < 2)
        {
            return;
        }

        var head = _repo.Head;
        _repo.Git("reset", "--quiet", "--hard", "HEAD~2");
        if (_repo.TryGit("cherry-pick", "--allow-empty", commits[0]).ExitCode != 0
            || _repo.TryGit("cherry-pick", "--allow-empty", commits[1]).ExitCode != 0)
        {
            // They touch the same lines: leave them as they were.
            _repo.TryGit("cherry-pick", "--abort");
            _repo.Git("reset", "--quiet", "--hard", head);
        }
    }

    // ---- what oxbow is asked to do ----

    private void Rewrite(string name)
    {
        var (head, tree) = (_repo.Head, _repo.Tree());
        var run = Oxbow(name, StartArguments(name));
        Settle(name, run, head, tree);
    }

    /// <summary>
    /// Resolves the conflicts and continues. "well" writes what the file should hold at this point of the replay;
    /// "theirs" and "ours" take one side whole, which is often wrong, and a wrong result must not survive.
    /// </summary>
    private void Resolve((string Name, string Head, string Tree) stopped, string how)
    {
        foreach (var file in _repo.Lines("diff", "--name-only", "--diff-filter=U"))
        {
            if (how == "well" && file == Shared)
            {
                _repo.Write(Shared, SharedSoFar(stopped.Head));
            }
            else if (_repo.TryGit("checkout", how == "ours" ? "--ours" : "--theirs", "--", file).ExitCode != 0)
            {
                _repo.TryGit("rm", "--quiet", "--force", "--", file);
            }
        }

        _repo.Git("add", "--all");
        var run = Oxbow($"{stopped.Name} --continue ({how})", stopped.Name, "--repo", _repo.Directory, "--continue");
        Settle(stopped.Name, run, stopped.Head, stopped.Tree);
    }

    private void Abort((string Name, string Head, string Tree) stopped)
    {
        var run = Oxbow($"{stopped.Name} --abort", stopped.Name, "--repo", _repo.Directory, "--abort");
        Expect(run.ExitCode == 0, "an abort of a stopped rewrite succeeds", run);
        _stopped = null;
        Expect(_repo.Head == stopped.Head, "an abort puts the branch back where it was", run);
        Over(stopped.Name, stopped.Tree, run);
    }

    private void AbortWithGitThenContinue((string Name, string Head, string Tree) stopped)
    {
        _repo.Git("rebase", "--abort");
        if (_random.Next(2) == 0)
        {
            Note("new change after git rebase --abort", AddChange);
        }

        var (head, tree) = (_repo.Head, _repo.Tree());
        var run = Oxbow($"{stopped.Name} --continue (after git rebase --abort)", stopped.Name, "--repo", _repo.Directory, "--continue");
        Expect(run.ExitCode == 2, "continuing a rewrite git has aborted cannot run", run);
        _stopped = null;
        Expect(_repo.Head == head, "and moves nothing", run);
        Over(stopped.Name, tree, run);
    }

    private void StartWhileStopped((string Name, string Head, string Tree) stopped)
    {
        var name = _random.Next(2) == 0 ? "fold" : "order";
        var head = _repo.Head;
        var run = Oxbow($"{name} (while {stopped.Name} is stopped)", StartArguments(name));
        Expect(run.ExitCode == 2, "a rewrite cannot start over one that is stopped", run);
        Expect(_repo.Head == head && _repo.RebaseInProgress && _repo.HasState(stopped.Name), "and leaves it as it was", run);
    }

    private void ResumeNothing()
    {
        var name = _random.Next(2) == 0 ? "fold" : "order";
        var flag = _random.Next(2) == 0 ? "--continue" : "--abort";
        var (head, tree) = (_repo.Head, _repo.Tree());
        var run = Oxbow($"{name} {flag} (nothing in progress)", name, "--repo", _repo.Directory, flag);
        Expect(run.ExitCode == 2, "there is nothing to resume", run);
        Expect(_repo.Head == head, "and nothing moves", run);
        Over(name, tree, run);
    }

    private void RewriteWithDirtyTree()
    {
        var name = _random.Next(2) == 0 ? "fold" : "order";
        var head = _repo.Head;
        _repo.Write("README.md", "# Tally\n\nnot committed\n");
        var run = Oxbow($"{name} (uncommitted changes)", StartArguments(name));
        Expect(run.ExitCode == 2, "a rewrite refuses a working tree with changes", run);
        Expect(_repo.Head == head && !_repo.RebaseInProgress && !_repo.HasState(name), "and starts nothing", run);
        Expect(_repo.Read("README.md") == "# Tally\n\nnot committed\n", "and keeps the changes", run);
        _repo.Git("checkout", "--", "README.md");
    }

    private void RewriteThatAHookRefuses()
    {
        var name = _random.Next(2) == 0 ? "fold" : "order";
        var hook = Path.Combine(_repo.Directory, ".git", "hooks", "pre-rebase");
        Directory.CreateDirectory(Path.GetDirectoryName(hook)!);
        File.WriteAllText(hook, "#!/bin/sh\necho 'the hook says no' >&2\nexit 1\n");
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(hook, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }

        var (head, tree) = (_repo.Head, _repo.Tree());
        var run = Oxbow($"{name} (a hook refuses the rebase)", StartArguments(name));
        File.Delete(hook);
        Expect(run.ExitCode != 3, "a rebase that never started is not a stop", run);
        Expect(_repo.Head == head, "and the branch stays where it was", run);
        Over(name, tree, run);
    }

    private void BadReference()
    {
        var command = new[] { "check", "status", "order" }[_random.Next(3)];
        var head = _repo.Head;
        var run = Oxbow($"{command} (no such upstream)", command, "--repo", _repo.Directory, "--upstream", "no-such-ref", "--prefix", Prefix);
        Expect(run.ExitCode == 2, "a reference that names nothing cannot run", run);
        Expect(_repo.Head == head && !_repo.RebaseInProgress, "and changes nothing", run);
    }

    private void ReadOnly(string what)
    {
        string[] arguments = what switch
        {
            "check" => ["check", "--json", .. StackArguments],
            "status" => ["status", "--json", .. StackArguments],
            _ => ["verify", "--list", .. StackArguments],
        };
        var before = Everything();
        var run = Oxbow(what, arguments);
        Expect(run.ExitCode is 0 or 1, "a read-only command reports, whatever the stack's state", run);
        Expect(Everything() == before, "a read-only command changes nothing", run);
        Expect(Parses(run.Output), "and its output is JSON", run);
    }

    // ---- what must hold ----

    /// <summary>After a rewrite was started or continued: it stopped, or it is over.</summary>
    private void Settle(string name, OxbowRun run, string head, string tree)
    {
        Expect((run.ExitCode == 3) == _repo.RebaseInProgress, "exit code 3 means a rewrite is stopped, and nothing else does", run);
        if (_repo.RebaseInProgress)
        {
            _stopped = (name, head, tree);
            Expect(_repo.HasState(name), "a stopped rewrite keeps its state, to be continued or aborted", run);
            return;
        }

        _stopped = null;
        Over(name, tree, run);
        if (_repo.Head == head)
        {
            return;
        }

        Expect(run.ExitCode is 0 or 1, "only a rewrite that worked moves the branch", run);
        Expect(_repo.Lines("for-each-ref", "--format=%(objectname)", "refs/oxbow/backup/").Contains(head), "the stack is backed up before it is rewritten", run);
        Expect(
            Authors(head).SequenceEqual(Authors("HEAD")),
            "a rewrite keeps every change, with its subject, author and date",
            run);

        var findings = Findings();
        if (name == "fold")
        {
            Expect(!findings.Contains("fixup-pending"), "after a fold nothing foldable is left", run);
            Expect((run.ExitCode == 1) == findings.Contains("fixup-orphan"), "a fold exits 1 exactly when a fixup named no change", run);
        }
        else
        {
            Expect(!findings.Contains("out-of-order"), "after an order, check finds nothing out of order", run);
            var ordered = _repo.Head;
            var again = Oxbow("order (again)", StartArguments("order"));
            Expect(again.ExitCode == 0 && _repo.Head == ordered, "a second order does nothing", again);
        }
    }

    /// <summary>What holds whenever no rewrite is in progress.</summary>
    private void Over(string name, string tree, OxbowRun run)
    {
        Expect(!_repo.RebaseInProgress, "no rebase is left in progress", run);
        Expect(_repo.Tree() == tree, "a command never changes the stack's result: the tree is what it was", run);
        Expect(!_repo.HasState(name), $"a {name} that is over leaves no state", run);
        Expect(_repo.Git("status", "--porcelain", "--untracked-files=no").Length == 0, "the working tree is clean", run);
        Expect(_repo.Git("symbolic-ref", "--short", "HEAD") == "main", "the branch is checked out", run);
        Expect(_repo.Git("rev-parse", Upstream) == _upstream && _repo.Git("merge-base", "HEAD", Upstream) == _upstream, "upstream is untouched", run);
    }

    private OxbowRun Oxbow(string label, params string[] arguments)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        var terminal = new Terminal(_ => null, OutputRedirected: true, ErrorRedirected: true);
        var run = new OxbowRun(label, Cli.Run(arguments, output, error, terminal), output.ToString(), error.ToString());
        _transcript.Add($"{_step,3}: oxbow {label} -> exit {run.ExitCode}, head {Short(_repo.Head)}, {_repo.Lines("rev-list", $"{_upstream}..HEAD").Length} commits");
        Expect(run.ExitCode is >= 0 and <= 3, "an oxbow command exits 0, 1, 2 or 3", run);
        Expect(
            !StackTrace().IsMatch(run.Output + run.Error),
            "an oxbow command never ends with a stack trace",
            run);
        return run;
    }

    private void Note(string what, Action act)
    {
        act();
        _transcript.Add($"{_step,3}: {what} -> head {Short(_repo.Head)}, {_repo.Lines("rev-list", $"{_upstream}..HEAD").Length} commits");
    }

    private void Expect(bool holds, string invariant, OxbowRun run)
    {
        if (!holds)
        {
            throw new SimulationException(
                $"Seed {Seed}, step {_step}: {invariant}.\n"
                + $"oxbow {run.Label} exited {run.ExitCode}\n{run.Output}{run.Error}\n"
                + $"Replay with OXBOW_SIMULATION_SEED={Seed}. The steps so far:\n{string.Join('\n', _transcript)}");
        }
    }

    // ---- reading the repository ----

    private string[] StackArguments => ["--repo", _repo.Directory, "--upstream", Upstream, "--prefix", Prefix];

    // Most of the time with the fork's merge rule; without it the manifest merges by lines, and conflicts more.
    private string[] StartArguments(string name)
    {
        string[] rule = _random.Next(4) == 0 ? [] : MergeRule;
        return name == "fold"
            ? ["fold", "--repo", _repo.Directory, "--onto", Upstream, .. rule]
            : ["order", "--json", .. StackArguments, .. rule];
    }

    /// <summary>Every ref, the checked-out commit and the working tree's state: what a read-only command must not change.</summary>
    private string Everything() =>
        _repo.Git("for-each-ref") + "\n" + _repo.Head + "\n" + _repo.Git("status", "--porcelain") + "\n" + _repo.RebaseInProgress;

    /// <summary>Each change's subject with who wrote it and when, sorted: fixups are left out, since a fold removes them.</summary>
    private string[] Authors(string head) =>
        [.. _repo.Lines("log", "--format=%s%x1f%an <%ae> %aI", $"{_upstream}..{head}")
            .Where(line => !line.StartsWith("fixup! ", StringComparison.Ordinal) && !line.StartsWith("squash! ", StringComparison.Ordinal))
            .Order(StringComparer.Ordinal)];

    private HashSet<string> Findings()
    {
        var check = Oxbow("check", ["check", "--json", .. StackArguments]);
        using var json = JsonDocument.Parse(check.Output);
        return [.. json.RootElement.GetProperty("findings").EnumerateArray().Select(finding => finding.GetProperty("code").GetString()!)];
    }

    /// <summary>
    /// The shared file as it should be with the commits replayed so far: the final file's lines, for the changes
    /// that are in, each with its fixup's edit only if that fixup is in.
    /// </summary>
    private string SharedSoFar(string finalHead)
    {
        var replayed = _repo.Lines("log", "--format=%s", $"{_upstream}..HEAD").Append(_repo.Git("log", "-1", "--format=%s", "REBASE_HEAD")).ToList();
        var edits = _repo.Git("show", "HEAD:" + Shared) + _repo.Git("show", "--format=", "REBASE_HEAD", "--", Shared);
        var lines = new List<string> { "features" };
        foreach (var line in _repo.Git("show", $"{finalHead}:{Shared}").Split('\n', StringSplitOptions.RemoveEmptyEntries).Skip(1))
        {
            var slug = line.Split(' ')[0];
            if (replayed.Any(subject => subject.StartsWith($"{Prefix}({slug}): ", StringComparison.Ordinal)))
            {
                lines.Add(edits.Contains(slug + " v2", StringComparison.Ordinal) ? slug + " v2" : slug);
            }
        }

        return string.Join('\n', lines) + "\n";
    }

    private List<(string Member, string Hash)> ManifestEntries() =>
        [.. ManifestEntry().Matches(_repo.Read(Manifest)).Select(match => (match.Groups[1].Value, match.Groups[2].Value))];

    private void SetManifest(IEnumerable<(string Member, string Hash)> entries) =>
        _repo.Write(
            Manifest,
            "[\n" + string.Join(",\n", entries.Select(e => $"  {{\"file\": \"src/{e.Member}.txt\", \"member\": \"{e.Member}\", \"sha256\": \"{e.Hash}\"}}")) + "\n]\n");

    private static bool Parses(string text)
    {
        try
        {
            using var json = JsonDocument.Parse(text);
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static string Short(string sha) => sha[..8];

    [GeneratedRegex("\"member\": \"([^\"]+)\", \"sha256\": \"([^\"]+)\"")]
    private static partial Regex ManifestEntry();

    [GeneratedRegex(@"Unhandled exception|^\s+at [\w.]+\(", RegexOptions.Multiline)]
    private static partial Regex StackTrace();
}

public sealed record OxbowRun(string Label, int ExitCode, string Output, string Error);

public sealed class SimulationException(string message) : Exception(message);
