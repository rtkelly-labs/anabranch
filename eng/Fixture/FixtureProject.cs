using System.Globalization;
using Oxbow.Core;
using Oxbow.Core.Git;

namespace Oxbow.Fixture;

/// <summary>One change of the fixture's stack: its record's fields, its code, and a later fix to it.</summary>
/// <param name="Number">Its number in the numbered stack, which is the order it was written in.</param>
/// <param name="Slug">Its slug.</param>
/// <param name="Title">Its title.</param>
/// <param name="Kind"><c>code</c> or <c>addition</c>.</param>
/// <param name="Group">Its group, or null.</param>
/// <param name="Needs">The slugs it depends on.</param>
/// <param name="Edit">What it does to the working tree.</param>
/// <param name="Fix">A fix made after it merged, which the untidy stack carries as a fixup; null when it has none.</param>
/// <param name="FixSubject">How that fixup's subject is written: <c>{0}</c> is the change's subject.</param>
public sealed record FixtureChange(
    int Number,
    string Slug,
    string Title,
    string Kind,
    string? Group,
    IReadOnlyList<string> Needs,
    Action<FixtureProject> Edit,
    Action<FixtureProject>? Fix = null,
    string FixSubject = "fixup! {0}")
{
    public string Subject => $"{FixtureProject.Prefix}({Slug}): {Title}";

    public string NumberedSubject => $"{FixtureProject.Prefix}({Number:D4}): {Title}";

    public string NumberedRecord => $"docs/changes/{Number:D4}-{Slug.Replace('_', '-')}.md";
}

/// <summary>
/// Builds the fixture project, <em>Tally</em>: a small upstream and the fork kept on it, as branches under
/// <c>fixture/</c> that share no commit with Oxbow's own history. Every test lane that needs a fork starts from
/// these branches, so they all speak about the same project.
/// </summary>
/// <remarks>
/// Every commit is reproducible: the author, the committer and their dates are fixed, and the machine's git
/// configuration is left out, so building the project anywhere gives the commits <c>fixture.json</c> pins. The
/// branches are also pushed to Oxbow's repository and protected there; nothing ever moves them. To change the
/// fixture, change this class, rebuild, and pin and push the new commits under a new name.
/// </remarks>
public sealed class FixtureProject
{
    public const string Prefix = "fork";
    public const string Manifest = "manifest.json";
    public const string Features = "src/features.txt";
    public const string Upstream = "fixture/upstream";
    public const string UpstreamNext = "fixture/upstream-next";
    public const string Stack = "fixture/stack";
    public const string Numbered = "fixture/numbered";
    public const string Pending = "fixture/pending";
    public const string Untidy = "fixture/untidy";

    /// <summary>The fork's merge rule, as <c>--merge</c> takes it.</summary>
    public const string MergeRule = Manifest + "=keyed-lines:values=sha256";

    private static readonly (string Name, string Email) UpstreamAuthor = ("Upstream Author", "author@upstream.invalid");
    private static readonly (string Name, string Email) Maintainer = ("Fork Maintainer", "maintainer@fork.invalid");
    private static readonly (string Name, string Email) Contributor = ("Fork Contributor", "contributor@fork.invalid");
    private static readonly DateTimeOffset Epoch = new(2020, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private readonly GitRepository _git;
    private readonly string _emptyConfig;

    private FixtureProject(string directory)
    {
        Directory = directory;
        _git = new GitRepository(directory);
        _emptyConfig = Path.Combine(directory, ".git", "fixture.gitconfig");
    }

    public string Directory { get; }

    /// <summary>The stack's changes, in the derived order: by dependencies, then group, then slug.</summary>
    public static IReadOnlyList<FixtureChange> Changes { get; } =
    [
        new(2, "count_empty_lines", "Count empty lines", "code", null, [],
            p =>
            {
                p.Append("src/count.txt", "empty lines: counted\n");
                p.Append("tests/count.txt", "an empty line is counted\n");
                p.Append(Features, "count_empty_lines\n");
            },
            p => p.Replace("src/count.txt", "empty lines: counted\n", "empty lines: counted, also the last\n"),
            "fixup! {0} (#12)"),
        new(3, "report_as_json", "Write the report as JSON", "code", null, ["count_empty_lines"],
            p =>
            {
                p.Append("src/report.txt", "format: json\n");
                p.Write("tests/report.txt", "the report is JSON\n");
                p.Append(Features, "report_as_json\n");
                p.AddManifestEntry("report_as_json", "b1");
            }),
        new(7, "report_heading_test", "Test the report's heading", "code", null, [],
            p => p.Write("tests/heading.txt", "the heading is Tally\n")),
        new(4, "sum_negative_numbers", "Sum negative numbers", "code", null, [],
            p =>
            {
                p.Replace("src/sum.txt", "whole numbers", "whole and negative numbers");
                p.Append("tests/sum.txt", "minus two and one is minus one\n");
                p.AddManifestEntry("sum_negative_numbers", "a1");
            },
            p => p.Replace(Manifest, "\"sha256\": \"a1\"", "\"sha256\": \"a2\"")),
        new(1, "fork_packaging_files", "Package the fork", "addition", "packaging", [],
            p => p.Write("packaging/fork.txt", "name: Tally.Fork\n")),
        new(8, "readme_fork_notes", "Describe the fork", "addition", "packaging", [],
            p => p.Write("docs/fork.md", "# The fork\n\nTally, with a few changes.\n")),
        new(5, "median_of_numbers", "Give the median", "code", "stats", [],
            p =>
            {
                p.Write("src/median.txt", "median: the middle number\n");
                p.Write("tests/median.txt", "the median of 1 2 9 is 2\n");
            },
            p => p.Write("tests/median_of_nothing.txt", "the median of nothing is nothing\n"),
            "squash! {0} (#15)"),
        new(6, "mode_of_numbers", "Give the mode", "code", "stats", ["median_of_numbers"],
            p =>
            {
                p.Append("src/median.txt", "mode: the most frequent number\n");
                p.Append("tests/median.txt", "the mode of 1 2 2 is 2\n");
            }),
    ];

    /// <summary>The numbered stack's map onto slugs, as <c>adopt-records --map</c> reads it.</summary>
    public static string Map =>
        string.Concat(Changes.OrderBy(change => change.Number).Select(change => $"{change.Number:D4}\t{change.Slug}\t{change.Group}\n"));

    /// <summary>Builds every fixture branch in a new repository at <paramref name="directory"/>, which must be new or empty.</summary>
    public static FixtureProject Build(string directory)
    {
        if (File.Exists(directory) || (System.IO.Directory.Exists(directory) && System.IO.Directory.EnumerateFileSystemEntries(directory).Any()))
        {
            throw new OxbowException($"'{directory}' is not empty: the fixture is built in a new directory");
        }

        System.IO.Directory.CreateDirectory(directory);
        var project = new FixtureProject(directory);

        // Without the machine's configuration, and with the pinned commits' hash, whatever the machine's default is.
        project.Git("init", "--quiet", "--object-format=sha1", "--template=", "--initial-branch=" + Upstream);
        File.WriteAllText(project._emptyConfig, "");
        project.Git("config", "core.autocrlf", "false");
        project.Git("config", "commit.gpgsign", "false");
        project.BuildUpstream();
        project.BuildStacks();
        project.BuildBroken();
        project.BuildStops();
        project.Git("checkout", "--quiet", Stack);
        return project;
    }

    private static readonly Lazy<FixtureProject> Built = new(() =>
        Build(Path.Combine(Path.GetTempPath(), "oxbow-fixture", Guid.NewGuid().ToString("N")[..12])));

    /// <summary>The fixture, built once for this process. Clone it; never work in it.</summary>
    public static FixtureProject Shared => Built.Value;

    /// <summary>Deletes this process's copy of the fixture, if it was built.</summary>
    public static void DeleteShared()
    {
        if (!Built.IsValueCreated || !System.IO.Directory.Exists(Built.Value.Directory))
        {
            return;
        }

        foreach (var file in System.IO.Directory.EnumerateFiles(Built.Value.Directory, "*", SearchOption.AllDirectories))
        {
            File.SetAttributes(file, FileAttributes.Normal);
        }

        System.IO.Directory.Delete(Built.Value.Directory, recursive: true);
    }

    /// <summary>
    /// Clones the fixture into <paramref name="directory"/>, as a maintainer would clone their fork: the fixture's
    /// branches are <c>origin/fixture/...</c>, and <paramref name="branch"/> is checked out as <c>main</c>.
    /// </summary>
    public static GitRepository Clone(string directory, string branch)
    {
        System.IO.Directory.CreateDirectory(directory);
        var git = new GitRepository(directory);
        git.Run("clone", "--quiet", "--no-checkout", Shared.Directory, ".");
        git.Run("config", "user.name", "Fork Maintainer");
        git.Run("config", "user.email", "maintainer@fork.invalid");
        git.Run("config", "core.autocrlf", "false");
        git.Run("config", "commit.gpgsign", "false");
        git.Run("checkout", "--quiet", "-B", "main", "origin/" + branch);
        return git;
    }

    /// <summary>Every fixture branch and its commit, by name.</summary>
    public IReadOnlyDictionary<string, string> Branches() =>
        Git("for-each-ref", "--format=%(refname:short) %(objectname)", "refs/heads/fixture/")
            .Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(line => line.Split(' '))
            .ToDictionary(parts => parts[0], parts => parts[1], StringComparer.Ordinal);

    // ---- the branches ----

    private void BuildUpstream()
    {
        Write("README.md", "# Tally\n\nCounts lines and sums numbers.\n");
        Write("src/count.txt", "count: lines\n");
        Write("tests/count.txt", "three lines are three\n");
        Commit("Start the tally", UpstreamAuthor);

        Write("src/sum.txt", "sum: whole numbers\n");
        Write("tests/sum.txt", "one and two is three\n");
        Commit("Sum numbers", UpstreamAuthor);

        Write("src/report.txt", "report: plain text\nheading: tally\n");
        Write(Features, "features\n");
        Write(Manifest, "[\n" + ManifestEntry("count", "u1") + "\n]\n");
        Commit("Report what was counted", UpstreamAuthor);

        Replace("src/report.txt", "heading: tally", "heading: Tally");
        Commit("Fix the report's heading", UpstreamAuthor);

        Branch(UpstreamNext, Upstream);
        Append("README.md", "\nReports go to standard output.\n");
        Commit("Say where reports go", UpstreamAuthor);
        Write("src/average.txt", "average: the sum over the count\n");
        Write("tests/average.txt", "the average of 2 and 4 is 3\n");
        Commit("Average numbers", UpstreamAuthor);
    }

    private void BuildStacks()
    {
        // The stack as Oxbow keeps it: every change with its fix folded in, in the derived order.
        Branch(Stack, Upstream);
        foreach (var change in Changes)
        {
            Apply(change, folded: true);
        }

        // The same stack with its fixes still waiting, as pull requests left them.
        Branch(Pending, Upstream);
        foreach (var change in Changes)
        {
            Apply(change, folded: false);
        }

        foreach (var change in Changes.Where(change => change.Fix is not null))
        {
            Fixup(change, change.Subject);
        }

        // Waiting fixes, and two changes that merged ahead of where the derived order puts them.
        Branch(Untidy, Upstream);
        var merged = Changes.Where(change => change.Slug is "readme_fork_notes" or "report_heading_test")
            .Concat(Changes.Where(change => change.Slug is not ("readme_fork_notes" or "report_heading_test")));
        foreach (var change in merged)
        {
            Apply(change, folded: false);
        }

        foreach (var change in Changes.Where(change => change.Fix is not null))
        {
            Fixup(change, change.Subject);
        }

        // The stack as a numbered tool kept it: in the order it was written, records under docs/changes.
        Branch(Numbered, Upstream);
        foreach (var change in Changes.OrderBy(change => change.Number))
        {
            change.Edit(this);
            var needs = change.Needs.Select(slug => Changes.Single(other => other.Slug == slug).Number.ToString("D4", CultureInfo.InvariantCulture));
            Write(change.NumberedRecord, Record(null, change.Title, change.Kind, needs, null, "legacy: kept\n"));
            Commit(change.NumberedSubject, Maintainer);
        }

        foreach (var change in Changes.Where(change => change.Fix is not null))
        {
            Fixup(change, change.NumberedSubject);
        }
    }

    // One branch for each thing `oxbow check` finds: the stack, and one commit or two that break one rule.
    private void BuildBroken()
    {
        Broken("merge-commit", () =>
        {
            Git("checkout", "--quiet", "-b", "side");
            Write("docs/side.md", "A side branch.\n");
            Commit($"fixup! {Prefix}(readme_fork_notes): Describe the fork", Contributor);
            Git("checkout", "--quiet", "fixture/broken/merge-commit");
            Merge("side", "Merge branch 'side'");
            Git("branch", "--quiet", "-D", "side");
        });
        Broken("not-a-change", () =>
        {
            Write("docs/notes.md", "Something to try.\n");
            Commit("wip: try something", Contributor);
        });
        Broken("fixup-orphan", () =>
        {
            Write("docs/notes.md", "A fix for a change that is not here.\n");
            Commit($"fixup! {Prefix}(no_such_change): Nothing", Contributor);
        });
        Broken("no-record", () =>
        {
            Append("src/count.txt", "trailing spaces: trimmed\n");
            Commit($"{Prefix}(trim_trailing_spaces): Trim trailing spaces", Contributor);
        });
        Broken("record-invalid", () =>
        {
            Append("src/count.txt", "trailing spaces: trimmed\n");
            Write("changes/trim_trailing_spaces.md", Record("trim_trailing_spaces", "Trim trailing spaces", "code", [], null).Replace("status: fork-only", "status: perhaps", StringComparison.Ordinal));
            Commit($"{Prefix}(trim_trailing_spaces): Trim trailing spaces", Contributor);
        });
        Broken("record-name", () =>
        {
            Append("src/count.txt", "trailing spaces: trimmed\n");
            Write("changes/trim_trailing_spaces.md", Record("trim_leading_spaces", "Trim trailing spaces", "code", [], null));
            Commit($"{Prefix}(trim_trailing_spaces): Trim trailing spaces", Contributor);
        });
        Broken("duplicate-change", () =>
        {
            Append("src/median.txt", "median: of an even count, the lower middle\n");
            Commit($"{Prefix}(median_of_numbers): Give the median", Contributor);
        });
        Broken("record-not-in-commit", () =>
        {
            Write("changes/trim_trailing_spaces.md", Record("trim_trailing_spaces", "Trim trailing spaces", "code", [], "trimming"));
            Write("docs/notes.md", "The record came first.\n");
            Commit($"fixup! {Prefix}(readme_fork_notes): Describe the fork", Contributor);
            Append("src/count.txt", "trailing spaces: trimmed\n");
            Commit($"{Prefix}(trim_trailing_spaces): Trim trailing spaces", Contributor);
        });
        Broken("no-commit", () =>
        {
            Write("changes/trim_trailing_spaces.md", Record("trim_trailing_spaces", "Trim trailing spaces", "code", [], null));
            Commit($"fixup! {Prefix}(readme_fork_notes): Describe the fork", Contributor);
        });
        Broken("unknown-dependency", () => Change("trim_trailing_spaces", "Trim trailing spaces", "code", ["no_such_change"], "src/count.txt", group: "trimming"));
        Broken("dependency-cycle", () =>
        {
            Change("trim_leading_spaces", "Trim leading spaces", "code", ["trim_trailing_spaces"], "src/sum.txt");
            Change("trim_trailing_spaces", "Trim trailing spaces", "code", ["trim_leading_spaces"], "src/count.txt");
        });
        Broken("out-of-order", () =>
        {
            Change("trim_trailing_spaces", "Trim trailing spaces", "code", [], "src/count.txt", group: "trimming");
            Change("trim_leading_spaces", "Trim leading spaces", "code", [], "src/sum.txt", group: "trimming");
        });
        Broken("addition-touches-upstream", () => Change("fork_readme_badge", "Add the fork's badge", "addition", [], "README.md", group: "website"));
    }

    // Stacks a rewrite cannot finish alone: it stops, to be continued or aborted.
    private void BuildStops()
    {
        // A fix to a line that the next change's line sits beside: folded back, the two collide.
        Branch("fixture/stops/fold", Stack);
        Replace(Features, "count_empty_lines\n", "count_empty_lines v2\n");
        Commit($"fixup! {Prefix}(count_empty_lines): Count empty lines", Contributor);

        // Two changes to the same lines whose records do not say which is first.
        Branch("fixture/stops/order", Stack);
        Change("trim_trailing_spaces", "Trim trailing spaces", "code", [], Features, group: "trimming");
        Change("trim_leading_spaces", "Trim leading spaces", "code", [], Features, group: "trimming");
    }

    private void Broken(string code, Action commits)
    {
        Branch("fixture/broken/" + code, Stack);
        commits();
    }

    // ---- what the commits are made of ----

    private void Apply(FixtureChange change, bool folded)
    {
        change.Edit(this);
        if (folded)
        {
            change.Fix?.Invoke(this);
        }

        Write($"changes/{change.Slug}.md", Record(change.Slug, change.Title, change.Kind, change.Needs, change.Group));
        Commit(change.Subject, Maintainer);
    }

    private void Fixup(FixtureChange change, string subject)
    {
        change.Fix!(this);
        Commit(string.Format(CultureInfo.InvariantCulture, change.FixSubject, subject), Contributor);
    }

    // A change of one line to one file, with its record.
    private void Change(string slug, string title, string kind, IReadOnlyList<string> needs, string file, string? group = null)
    {
        Append(file, slug + "\n");
        Write($"changes/{slug}.md", Record(slug, title, kind, needs, group));
        Commit($"{Prefix}({slug}): {title}", Contributor);
    }

    private static string Record(string? slug, string title, string kind, IEnumerable<string> needs, string? group, string extra = "") =>
        "---\n"
        + (slug is null ? "" : $"slug: {slug}\n")
        + $"title: \"{title}\"\nstatus: fork-only\nkind: {kind}\n"
        + (kind == "code" ? "evidence: failing-test\n" : "")
        + $"depends_on: [{string.Join(", ", needs)}]\n"
        + (group is null ? "" : $"group: {group}\n")
        + extra
        + $"---\n\n# {title}\n\nWhy the fork needs it.\n";

    private static string ManifestEntry(string member, string hash) =>
        $"  {{\"file\": \"src/{member}.txt\", \"member\": \"{member}\", \"sha256\": \"{hash}\"}}";

    public void AddManifestEntry(string member, string hash) =>
        Replace(Manifest, "}\n]\n", "},\n" + ManifestEntry(member, hash) + "\n]\n");

    public string Read(string path) => File.ReadAllText(Path.Combine(Directory, path));

    public void Write(string path, string text)
    {
        var full = Path.Combine(Directory, path);
        System.IO.Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        File.WriteAllText(full, text);
    }

    public void Append(string path, string text) => Write(path, Read(path) + text);

    public void Replace(string path, string old, string with)
    {
        var text = Read(path);
        if (!text.Contains(old, StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"{path} does not have '{old}'");
        }

        Write(path, text.Replace(old, with, StringComparison.Ordinal));
    }

    private void Branch(string name, string from) => Git("checkout", "--quiet", "-b", name, from);

    private void Commit(string subject, (string Name, string Email) who)
    {
        Git("add", "--all");
        Git(Identity(who), "commit", "--quiet", "-m", subject);
    }

    private void Merge(string branch, string subject) =>
        Git(Identity(Maintainer), "merge", "--quiet", "--no-ff", "-m", subject, branch);

    // Each commit is a minute after its parent, whoever makes it and whenever the project is built.
    private Dictionary<string, string> Identity((string Name, string Email) who)
    {
        var count = _git.TryRun("rev-list", "--count", "HEAD") is { ExitCode: 0 } result ? int.Parse(result.Output.Trim(), CultureInfo.InvariantCulture) : 0;
        var time = Epoch.AddMinutes(count).ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);
        return new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["GIT_AUTHOR_NAME"] = who.Name,
            ["GIT_AUTHOR_EMAIL"] = who.Email,
            ["GIT_AUTHOR_DATE"] = time,
            ["GIT_COMMITTER_NAME"] = who.Name,
            ["GIT_COMMITTER_EMAIL"] = who.Email,
            ["GIT_COMMITTER_DATE"] = time,
        };
    }

    private string Git(params string[] args) => Git([], args);

    private string Git(Dictionary<string, string> environment, params string[] args)
    {
        environment["GIT_CONFIG_GLOBAL"] = _emptyConfig;
        environment["GIT_CONFIG_NOSYSTEM"] = "1";
        return _git.Run(args, environment).TrimEnd('\n');
    }
}
