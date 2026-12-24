using Oxbow.Core.Records;

namespace Oxbow.Core.Stack;

/// <summary>
/// Every way a stack can fail to be upstream plus its recorded changes, in the derived order. The findings come
/// in a fixed order: merges, records, commits, records without commits, dependencies, then order.
/// </summary>
public static class StackRules
{
    public static IReadOnlyList<Finding> Check(StackSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        var findings = new List<Finding>();
        var prefix = snapshot.Settings.Prefix;

        foreach (var merge in snapshot.Merges)
        {
            findings.Add(Problem(
                FindingCode.MergeCommit,
                $"{Short(merge)} is a merge commit above the base: the stack is linear, so rebase it",
                commit: merge));
        }

        foreach (var problem in snapshot.RecordProblems)
        {
            findings.Add(Problem(FindingCode.RecordInvalid, problem.ToString(), SlugOfPath(problem.Path)));
        }

        foreach (var record in snapshot.Records.Values.OrderBy(record => record.Slug, StringComparer.Ordinal))
        {
            var expected = RecordPath(snapshot, record.Slug);
            if (!string.Equals(record.Path, expected, StringComparison.Ordinal))
            {
                findings.Add(Problem(FindingCode.RecordName, $"{record.Path} has slug {record.Slug}: name it {expected}", record.Slug));
            }
        }

        var changes = new List<(string Slug, StackCommit Commit)>();
        var fixups = new List<(string Slug, StackCommit Commit)>();
        foreach (var commit in snapshot.Commits)
        {
            switch (snapshot.SubjectOf(commit))
            {
                case ChangeSubject change:
                    changes.Add((change.Slug, commit));
                    break;
                case FixupSubject fixup:
                    fixups.Add((fixup.Slug, commit));
                    break;
                default:
                    findings.Add(Problem(
                        FindingCode.NotAChange,
                        $"{commit.ShortSha} '{commit.Subject}' is not a change: subjects are '{prefix}(<slug>): <title>', or a fixup of one",
                        commit: commit.Sha));
                    break;
            }
        }

        var firstCommit = new Dictionary<string, StackCommit>(StringComparer.Ordinal);
        foreach (var (slug, commit) in changes)
        {
            if (!firstCommit.TryAdd(slug, commit))
            {
                findings.Add(Problem(
                    FindingCode.DuplicateChange,
                    $"{prefix}({slug}) has more than one commit ({firstCommit[slug].ShortSha} and {commit.ShortSha}): squash them into one",
                    slug,
                    commit.Sha));
                continue;
            }

            if (!snapshot.Records.TryGetValue(slug, out var record))
            {
                var path = RecordPath(snapshot, slug);
                if (!snapshot.RecordProblems.Any(problem => problem.Path == path))
                {
                    findings.Add(Problem(FindingCode.NoRecord, $"{prefix}({slug}) has no record {path}", slug, commit.Sha));
                }

                continue;
            }

            if (!commit.Files.Contains(record.Path, StringComparer.Ordinal))
            {
                findings.Add(Problem(
                    FindingCode.RecordNotInCommit,
                    $"{prefix}({slug}): its record {record.Path} must be added or changed in its own commit, {commit.ShortSha}",
                    slug,
                    commit.Sha));
            }

            if (record.Kind == ChangeKind.Addition)
            {
                var touched = fixups.Where(fixup => fixup.Slug == slug).Select(fixup => fixup.Commit).Prepend(commit)
                    .SelectMany(each => each.Files)
                    .Where(snapshot.UpstreamPaths.Value.Contains)
                    .Distinct(StringComparer.Ordinal)
                    .Order(StringComparer.Ordinal)
                    .ToList();
                if (touched.Count > 0)
                {
                    findings.Add(Problem(
                        FindingCode.AdditionTouchesUpstream,
                        $"{prefix}({slug}) is an addition but changes upstream's files ({string.Join(", ", touched)}): make it kind: code, or move those edits to a code change",
                        slug,
                        commit.Sha));
                }
            }
        }

        foreach (var (slug, commit) in fixups)
        {
            findings.Add(firstCommit.ContainsKey(slug)
                ? Notice(FindingCode.FixupPending, $"{commit.ShortSha} '{commit.Subject}' is waiting to be folded: run `oxbow fold`", slug, commit.Sha)
                : Problem(FindingCode.FixupOrphan, $"{commit.ShortSha} '{commit.Subject}' fixes {prefix}({slug}), which has no change commit", slug, commit.Sha));
        }

        foreach (var record in snapshot.Records.Values.Where(record => !firstCommit.ContainsKey(record.Slug)).OrderBy(record => record.Slug, StringComparer.Ordinal))
        {
            findings.Add(Problem(FindingCode.NoCommit, $"{record.Path} has no commit {prefix}({record.Slug})", record.Slug));
        }

        foreach (var record in snapshot.Records.Values.OrderBy(record => record.Slug, StringComparer.Ordinal))
        {
            foreach (var dependency in record.DependsOn.Where(dependency => !snapshot.Records.ContainsKey(dependency)))
            {
                findings.Add(Problem(
                    FindingCode.UnknownDependency,
                    $"{prefix}({record.Slug}) depends on {dependency}, which is not in the stack",
                    record.Slug));
            }
        }

        var order = StackOrder.Derive(snapshot.Records.Values);
        foreach (var cycle in order.Cycles)
        {
            findings.Add(Problem(
                FindingCode.DependencyCycle,
                $"depends_on has a cycle: {string.Join(" -> ", cycle)}",
                cycle[0]));
        }

        if (OutOfPlace(order, firstCommit, changes) is { } outOfPlace)
        {
            findings.Add(Problem(
                FindingCode.OutOfOrder,
                $"{prefix}({outOfPlace.Actual}) is change {outOfPlace.Position}, but the derived order puts {prefix}({outOfPlace.Expected}) there: run `oxbow order`",
                outOfPlace.Actual,
                firstCommit[outOfPlace.Actual].Sha));
        }

        return findings;
    }

    /// <summary>
    /// The first change whose commit is not where the derived order puts it. Only changes with both a commit and
    /// a place in the order take part; the other rules report the rest.
    /// </summary>
    private static (int Position, string Actual, string Expected)? OutOfPlace(
        StackOrderResult order,
        Dictionary<string, StackCommit> firstCommit,
        List<(string Slug, StackCommit Commit)> changes)
    {
        var ordered = order.Slugs.ToHashSet(StringComparer.Ordinal);
        var actual = changes.Select(change => change.Slug).Distinct(StringComparer.Ordinal).Where(ordered.Contains).ToList();
        var expected = order.Slugs.Where(firstCommit.ContainsKey).ToList();
        for (var i = 0; i < actual.Count; i++)
        {
            if (!string.Equals(actual[i], expected[i], StringComparison.Ordinal))
            {
                return (i + 1, actual[i], expected[i]);
            }
        }

        return null;
    }

    private static string RecordPath(StackSnapshot snapshot, string slug) =>
        $"{snapshot.Settings.ChangesDirectory.TrimEnd('/')}/{slug}.md";

    private static string? SlugOfPath(string path)
    {
        var name = Path.GetFileNameWithoutExtension(path);
        return Records.Slug.IsValid(name) ? name : null;
    }

    private static string Short(string sha) => sha.Length > 10 ? sha[..10] : sha;

    private static Finding Problem(string code, string message, string? slug = null, string? commit = null) =>
        new(FindingSeverity.Problem, code, message, slug, commit);

    private static Finding Notice(string code, string message, string? slug = null, string? commit = null) =>
        new(FindingSeverity.Notice, code, message, slug, commit);
}
