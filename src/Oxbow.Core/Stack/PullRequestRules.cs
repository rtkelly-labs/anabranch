using Oxbow.Core.Records;

namespace Oxbow.Core.Stack;

/// <summary>
/// What a pull request into the stack must satisfy. It is squash-merged, so its own commits are not the stack's:
/// its title becomes the one commit's subject and must name a change, whose record must be valid; a new change must
/// bring its record.
/// Pure: the caller reads the pull request.
/// </summary>
public static class PullRequestRules
{
    /// <param name="settings">The stack's prefix and where its records are.</param>
    /// <param name="title">The pull request's title.</param>
    /// <param name="changed">Every path the pull request adds, changes or removes.</param>
    /// <param name="read">A file's text at the pull request's head, or null when it has none.</param>
    public static IReadOnlyList<Finding> Check(
        StackSettings settings,
        string title,
        IReadOnlyCollection<string> changed,
        Func<string, string?> read)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(changed);
        ArgumentNullException.ThrowIfNull(read);
        var prefix = settings.Prefix;
        switch (Subject.Parse(prefix, title))
        {
            case FixupSubject fixup:
                // A list, not [..]: a one-element collection expression makes a compiler type outside Oxbow.Core.
                return read(RecordPath(settings, fixup.Slug)) is { } fixedRecord
                    ? CheckRecord(settings, fixup.Slug, fixedRecord)
                    : new List<Finding> { Problem(FindingCode.FixupOrphan, $"'{title}' fixes {prefix}({fixup.Slug}), which has no record {RecordPath(settings, fixup.Slug)}", fixup.Slug) };

            case ChangeSubject change:
                return CheckChange(settings, change.Slug, changed, read);

            default:
                return new List<Finding>
                {
                    Problem(
                        FindingCode.NotAChange,
                        $"'{title}' is not a change: the title becomes the squash commit, so it is '{prefix}(<slug>): <title>', or a fixup of one"),
                };
        }
    }

    private static List<Finding> CheckChange(
        StackSettings settings,
        string slug,
        IReadOnlyCollection<string> changed,
        Func<string, string?> read)
    {
        var prefix = settings.Prefix;
        var path = RecordPath(settings, slug);
        if (read(path) is not { } text)
        {
            return new List<Finding> { Problem(FindingCode.NoRecord, $"{prefix}({slug}) has no record {path}", slug) };
        }

        var findings = new List<Finding>();
        if (!changed.Contains(path, StringComparer.Ordinal))
        {
            findings.Add(Problem(
                FindingCode.RecordNotInCommit,
                $"{prefix}({slug}): its record {path} must be added or changed in this pull request",
                slug));
        }

        findings.AddRange(CheckRecord(settings, slug, text));
        return findings;
    }

    /// <summary>The record the title names must be valid, and that change's.</summary>
    private static List<Finding> CheckRecord(StackSettings settings, string slug, string text)
    {
        var path = RecordPath(settings, slug);
        var findings = new List<Finding>();
        var result = ChangeRecord.Parse(path, text);
        findings.AddRange(result.Problems.Select(problem => Problem(FindingCode.RecordInvalid, problem.ToString(), slug)));
        if (result.Record is { } record && !string.Equals(record.Slug, slug, StringComparison.Ordinal))
        {
            findings.Add(Problem(FindingCode.RecordName, $"{path} has slug {record.Slug}: the title names {slug}", slug));
        }

        return findings;
    }

    private static string RecordPath(StackSettings settings, string slug) =>
        $"{settings.ChangesDirectory.TrimEnd('/')}/{slug}.md";

    private static Finding Problem(string code, string message, string? slug = null) =>
        new(FindingSeverity.Problem, code, message, slug);
}
