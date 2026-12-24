namespace Oxbow.Core.Merging;

/// <summary>The outcome of a keyed merge: the merged text, the entries that conflict, or a file it cannot merge.</summary>
public sealed record KeyedMergeResult(string? Merged, IReadOnlyList<string> Conflicts, string? NotKeyed)
{
    public bool Clean => Merged != null;

    internal static KeyedMergeResult Of(string merged) => new(merged, [], null);

    internal static KeyedMergeResult Conflicting(IReadOnlyList<string> conflicts) => new(null, conflicts, null);

    internal static KeyedMergeResult Declined(string reason) => new(null, [], reason);
}
