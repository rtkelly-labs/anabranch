using Oxbow.Core.Stack;

namespace Oxbow.Core.Ordering;

/// <summary>
/// What <c>oxbow order</c> would do to a stack: nothing, because something else must be fixed first
/// (<see cref="Blocking"/>); nothing, because the changes are already in the derived order; or replay
/// <see cref="Picks"/>, the stack's commits in the derived order.
/// </summary>
/// <param name="Blocking">The findings that stop an order: every problem but <c>out-of-order</c>, and pending fixups.</param>
/// <param name="InOrder">Whether the changes are already in the derived order.</param>
/// <param name="Picks">Every commit of the stack, in the order to replay it.</param>
public sealed record OrderPlan(IReadOnlyList<Finding> Blocking, bool InOrder, IReadOnlyList<StackCommit> Picks)
{
    /// <summary>Plans the order of a stack. Pure: it reads only the snapshot.</summary>
    public static OrderPlan For(StackSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        var findings = StackRules.Check(snapshot);
        var blocking = findings
            .Where(finding => finding.Code == FindingCode.FixupPending || (finding.IsProblem && finding.Code != FindingCode.OutOfOrder))
            .ToList();
        var inOrder = findings.All(finding => finding.Code != FindingCode.OutOfOrder);
        if (blocking.Count > 0 || inOrder)
        {
            return new OrderPlan(blocking, inOrder, []);
        }

        // With nothing blocking, every commit is the one commit of a recorded change, and every change has a place.
        var commits = snapshot.Commits.ToDictionary(
            commit => snapshot.SubjectOf(commit) is ChangeSubject change
                ? change.Slug
                : throw new OxbowException($"{commit.ShortSha} is not a change"),
            StringComparer.Ordinal);
        var picks = StackOrder.Derive(snapshot.Records.Values).Slugs
            .Where(commits.ContainsKey)
            .Select(slug => commits[slug])
            .ToList();
        if (picks.Count != snapshot.Commits.Count)
        {
            throw new OxbowException("the derived order does not place every commit of the stack");
        }

        return new OrderPlan([], false, picks);
    }

    /// <summary>The slugs of the changes whose place in the stack the picks change, in the new order.</summary>
    public IReadOnlyList<string> Moved(StackSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        return [.. Picks
            .Select((commit, index) => (commit, index))
            .Where(pick => snapshot.Commits[pick.index].Sha != pick.commit.Sha)
            .Select(pick => ((ChangeSubject)snapshot.SubjectOf(pick.commit)).Slug)];
    }
}
