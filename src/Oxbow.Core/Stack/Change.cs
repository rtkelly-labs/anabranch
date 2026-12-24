using System.Collections.Immutable;

namespace Oxbow.Core.Stack;

/// <summary>
/// One file's edit in a change: the content it expects before and leaves after. Null is an absent file. A whole
/// file stands in for a hunk, so any other edit to the same file is a conflict.
/// </summary>
public sealed record Edit(string Path, string? Before, string? After);

/// <summary>
/// One change in the stack (docs/design/changes.md): its slug, the wave it belongs to (1 is innermost), its group,
/// the changes it depends on, and its edits.
/// </summary>
public sealed record Change(string Slug, int Wave, string Group, ImmutableArray<string> DependsOn, ImmutableArray<Edit> Edits)
{
    public override string ToString() =>
        $"{Slug} (wave {Wave}, {Group}, after [{string.Join(", ", DependsOn)}]: " +
        string.Join(", ", Edits.Select(e => $"{e.Path} {e.Before ?? "-"}->{e.After ?? "-"}")) + ")";
}
