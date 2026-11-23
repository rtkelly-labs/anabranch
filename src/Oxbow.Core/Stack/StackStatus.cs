using Oxbow.Core.Records;

namespace Oxbow.Core.Stack;

/// <summary>One change as the stack has it: its commit, its record if it has a valid one, and its pending fixups.</summary>
/// <param name="Number">Its 1-based place in the derived order, or 0 when it has none (no record, or a cycle).</param>
public sealed record ChangeRow(int Number, string Slug, StackCommit Commit, ChangeRecord? Record, IReadOnlyList<StackCommit> Fixups);

/// <summary>The stack's changes, one row for each, in commit order.</summary>
public static class StackStatus
{
    public static IReadOnlyList<ChangeRow> Rows(StackSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        var order = StackOrder.Derive(snapshot.Records.Values);
        var fixups = snapshot.Commits
            .Select(commit => (Commit: commit, Subject: snapshot.SubjectOf(commit)))
            .Where(each => each.Subject is FixupSubject)
            .ToLookup(each => ((FixupSubject)each.Subject).Slug, each => each.Commit, StringComparer.Ordinal);

        var rows = new List<ChangeRow>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var commit in snapshot.Commits)
        {
            if (snapshot.SubjectOf(commit) is ChangeSubject change && seen.Add(change.Slug))
            {
                rows.Add(new ChangeRow(
                    order.NumberOf(change.Slug),
                    change.Slug,
                    commit,
                    snapshot.Records.GetValueOrDefault(change.Slug),
                    [.. fixups[change.Slug]]));
            }
        }

        return rows;
    }
}
