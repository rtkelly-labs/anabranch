using Oxbow.Core.Git;
using Oxbow.Core.Stack;

namespace Oxbow.Core.Adoption;

/// <summary>How to adopt a numbered stack.</summary>
/// <param name="Upstream">Upstream's branch or commit; the stack starts at merge-base(HEAD, upstream).</param>
/// <param name="FromPrefix">The word before the number in the old subjects, as in <c>lake(0001): ...</c>.</param>
/// <param name="FromDirectory">Where the numbered records are, from the repository root.</param>
/// <param name="Map">The number to slug, and group, of every change.</param>
/// <param name="Prefix">The word the new subjects start with.</param>
/// <param name="Clock">The time that names the backup ref.</param>
public sealed record AdoptionOptions(
    string Upstream,
    string FromPrefix,
    string FromDirectory,
    AdoptionMap Map,
    string Prefix,
    TimeProvider Clock);

/// <param name="Before">The head before the adoption.</param>
/// <param name="After">The head after it.</param>
/// <param name="Backup">The backup ref of the old stack.</param>
/// <param name="Applied">The map entries the stack used, by number.</param>
/// <param name="Dropped">The fields removed from the records at the head, with their values.</param>
/// <param name="Findings">What <c>oxbow check</c> finds on the adopted stack.</param>
public sealed record AdoptionResult(
    string Before,
    string After,
    string Backup,
    IReadOnlyList<AdoptionEntry> Applied,
    IReadOnlyList<DroppedField> Dropped,
    IReadOnlyList<Finding> Findings)
{
    /// <summary>The problems left: every one but <c>out-of-order</c>, which <c>oxbow order</c> fixes next.</summary>
    public IReadOnlyList<Finding> Problems =>
        [.. Findings.Where(finding => finding.IsProblem && finding.Code != FindingCode.OutOfOrder)];

    public bool NeedsOrder => Findings.Any(finding => finding.Code == FindingCode.OutOfOrder);
}

/// <summary>
/// Moves a numbered stack, like Lake.Stack's, onto slugs: every record <c>&lt;from&gt;/NNNN-*.md</c> becomes
/// <c>changes/&lt;slug&gt;.md</c>, and every subject <c>from(NNNN)</c> becomes <c>prefix(slug)</c>.
/// </summary>
/// <remarks>
/// The rewrite is plumbing only, with no rebase, so it cannot conflict: each commit's tree is read into a
/// temporary index, its records are converted, and the commit is written again with its author, committer, dates
/// and body. Every path but the records is checked to be identical at every step. The old stack is backed up
/// under <c>refs/oxbow/backup/</c> first, and the branch is moved locally; nothing is pushed.
/// </remarks>
public static class RecordAdoption
{
    private const string Name = "adopt-records";
    private const string ChangesDirectory = "changes";
    private static readonly string[] WriteTree = ["write-tree"];

    public static AdoptionResult Run(GitRepository git, AdoptionOptions options)
    {
        ArgumentNullException.ThrowIfNull(git);
        ArgumentNullException.ThrowIfNull(options);
        if (git.RebaseInProgress() || !git.IsClean())
        {
            throw new OxbowException("adopt-records needs a clean working tree with no rebase in progress");
        }

        var before = git.Resolve("HEAD");
        var stackBase = git.Run("merge-base", before, git.Resolve(options.Upstream));
        if (git.Lines("rev-list", "--merges", $"{stackBase}..{before}").Count > 0)
        {
            throw new OxbowException("the stack has merge commits; adopt-records rewrites a linear stack only");
        }

        var commits = git.Lines("rev-list", "--reverse", $"{stackBase}..{before}");
        var from = options.FromDirectory.Trim('/');
        if (options.Map.Check(StackNumbers(git, options, from, before, commits)) is { Count: > 0 } mapProblems)
        {
            throw new OxbowException("the map does not fit the stack: " + string.Join("; ", mapProblems));
        }

        var work = git.GitPath("oxbow/" + Name);
        Directory.CreateDirectory(work);
        var index = Path.Combine(work, "index");
        var environment = new Dictionary<string, string> { ["GIT_INDEX_FILE"] = index };
        var blobs = new Dictionary<(string Blob, AdoptionEntry Entry), (string Sha, IReadOnlyList<DroppedField> Dropped)>();
        var applied = new SortedDictionary<int, AdoptionEntry>();
        IReadOnlyList<DroppedField> dropped = [];
        var parent = stackBase;
        try
        {
            foreach (var commit in commits)
            {
                git.Run(["read-tree", commit], environment);
                var converted = new List<DroppedField>();
                var taken = git.Paths("ls-tree", "-z", "--full-tree", "--name-only", commit, "--", ChangesDirectory + "/").ToHashSet(StringComparer.Ordinal);
                foreach (var (path, blob, entry) in Records(git, options.Map, from, commit))
                {
                    applied[entry.Number] = entry;
                    var destination = $"{ChangesDirectory}/{entry.Slug}.md";
                    if (!taken.Add(destination))
                    {
                        throw new OxbowException($"{path} would become {destination}, which {commit[..7]} already has; nothing was moved");
                    }

                    if (!blobs.TryGetValue((blob, entry), out var written))
                    {
                        // The blob as it is: Run would trim its final newline.
                        var record = RecordConversion.Convert(path, git.TryRun("cat-file", "blob", blob).Output, entry, options.Map);
                        var file = Path.Combine(work, "record");
                        File.WriteAllText(file, record.Text);
                        written = (git.Run("hash-object", "-w", "--no-filters", file), record.Dropped);
                        blobs[(blob, entry)] = written;
                    }

                    converted.AddRange(written.Dropped);
                    git.Run(["update-index", "--force-remove", path], environment);
                    git.Run(["update-index", "--add", "--cacheinfo", $"100644,{written.Sha},{destination}"], environment);
                }

                var tree = git.Run(WriteTree, environment);
                parent = Recommit(git, work, commit, tree, parent, options);
                EnsureOnlyRecordsChanged(git, commit, parent, from);
                dropped = converted;
            }
        }
        finally
        {
            File.Delete(index);
        }

        var backup = Backups.Create(git, before, options.Clock, Name);

        // The working tree is clean, so --keep moves the branch and updates the files safely.
        git.Run("reset", "--keep", parent);
        var snapshot = StackSnapshot.Load(new GitStackSource(git), new StackSettings(options.Upstream, options.Prefix));
        return new AdoptionResult(before, parent, backup, [.. applied.Values], dropped, StackRules.Check(snapshot));
    }

    /// <summary>The numbers the stack uses: in its subjects, and in the records at its head.</summary>
    private static HashSet<int> StackNumbers(GitRepository git, AdoptionOptions options, string from, string head, IReadOnlyList<string> commits)
    {
        var numbers = new HashSet<int>();
        foreach (var commit in commits)
        {
            if (SubjectRewrite.NumberOf(options.FromPrefix, git.Run("log", "-1", "--format=%s", commit)) is { } number)
            {
                numbers.Add(number);
            }
        }

        var listing = git.TryRun("ls-tree", "-z", "--name-only", $"{head}:{from}");
        foreach (var path in listing.ExitCode == 0 ? listing.Output.Split('\0', StringSplitOptions.RemoveEmptyEntries) : [])
        {
            if (RecordNumber(path) is { } number)
            {
                numbers.Add(number);
            }
        }

        return numbers;
    }

    /// <summary>The numbered records directly in <paramref name="from"/> at a commit, with their blobs and entries.</summary>
    private static IEnumerable<(string Path, string Blob, AdoptionEntry Entry)> Records(GitRepository git, AdoptionMap map, string from, string commit)
    {
        foreach (var line in git.Paths("ls-tree", "-z", "--full-tree", commit, "--", from + "/"))
        {
            // <mode> SP <type> SP <sha> TAB <path>
            var tab = line.IndexOf('\t', StringComparison.Ordinal);
            var path = line[(tab + 1)..];
            var meta = line[..tab].Split(' ');
            if (meta[1] != "blob" || RecordNumber(Path.GetFileName(path)) is not { } number)
            {
                continue;
            }

            yield return (path, meta[2], map.Find(number) ?? throw new OxbowException($"{path} is not in the map"));
        }
    }

    /// <summary>The number of a record's file name, <c>NNNN-anything.md</c>; null for any other file.</summary>
    public static int? RecordNumber(string fileName)
    {
        ArgumentNullException.ThrowIfNull(fileName);
        var dash = fileName.IndexOf('-', StringComparison.Ordinal);
        return dash > 0 && fileName.EndsWith(".md", StringComparison.Ordinal) ? AdoptionMap.Number(fileName[..dash]) : null;
    }

    /// <summary>Writes the commit again on a new tree and parent, with the same author, committer and dates.</summary>
    private static string Recommit(GitRepository git, string work, string commit, string tree, string parent, AdoptionOptions options)
    {
        var people = git.Run("log", "-1", "--format=%an%n%ae%n%ad%n%cn%n%ce%n%cd", "--date=raw", commit).Split('\n');
        var raw = git.TryRun("cat-file", "commit", commit).Output;
        var message = raw[(raw.IndexOf("\n\n", StringComparison.Ordinal) + 2)..];
        var file = Path.Combine(work, "message");
        File.WriteAllText(file, SubjectRewrite.Rewrite(message, options.FromPrefix, options.Prefix, options.Map));
        return git.Run(["commit-tree", tree, "-p", parent, "-F", file], new Dictionary<string, string>
        {
            ["GIT_AUTHOR_NAME"] = people[0],
            ["GIT_AUTHOR_EMAIL"] = people[1],
            ["GIT_AUTHOR_DATE"] = people[2],
            ["GIT_COMMITTER_NAME"] = people[3],
            ["GIT_COMMITTER_EMAIL"] = people[4],
            ["GIT_COMMITTER_DATE"] = people[5],
        });
    }

    /// <summary>Fails the adoption, before anything moves, if a commit changed any path but its records.</summary>
    private static void EnsureOnlyRecordsChanged(GitRepository git, string original, string rewritten, string from)
    {
        foreach (var path in git.Paths("diff-tree", "-z", "-r", "--name-only", "--no-renames", original, rewritten))
        {
            var directory = Path.GetDirectoryName(path)?.Replace('\\', '/') ?? "";
            var record = (directory == from && RecordNumber(Path.GetFileName(path)) is not null)
                || (directory == ChangesDirectory && path.EndsWith(".md", StringComparison.Ordinal));
            if (!record)
            {
                throw new OxbowException($"the rewrite of {original[..7]} changed {path}, which is not a record; nothing was moved");
            }
        }
    }
}
