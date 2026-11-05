using System.Collections.Immutable;

namespace Oxbow.Core.Stack;

/// <summary>Why an operation on the stack was refused.</summary>
public enum RefusalKind
{
    /// <summary>A change with that slug is already in the stack.</summary>
    DuplicateSlug,
    /// <summary>No change in the stack has that slug.</summary>
    UnknownChange,
    /// <summary>The change would depend on itself.</summary>
    SelfDependency,
    /// <summary>The dependency is in an outer wave: layering is strict (docs/design/waves.md).</summary>
    OuterWaveDependency,
    /// <summary>The dependency would close a cycle; the refusal names the changes in it.</summary>
    Cycle,
    /// <summary>The change does not depend on that one, or already does.</summary>
    DependencyUnchanged,
    /// <summary>Other changes depend on it; the refusal names them.</summary>
    HasDependents,
    /// <summary>A change must edit at least one file, and each file once.</summary>
    InvalidEdits,
}

/// <summary>A refused operation and the changes it names.</summary>
public sealed record Refusal(RefusalKind Kind, ImmutableArray<string> Names)
{
    public override string ToString() => $"{Kind} [{string.Join(", ", Names)}]";
}

/// <summary>The stack after an operation, or why it was refused.</summary>
public sealed record StackResult(ChangeStack? Stack, Refusal? Refusal)
{
    public static StackResult Accepted(ChangeStack stack) => new(stack, null);

    public static StackResult Refused(RefusalKind kind, params IEnumerable<string> names) =>
        new(null, new Refusal(kind, [.. names]));
}

/// <summary>The tree the stack builds, or the first change that does not apply and the file it conflicts on.</summary>
public sealed record ApplyResult(Tree? Tree, string? ConflictSlug, string? ConflictPath)
{
    public override string ToString() => Tree is not null ? Tree.ToString() : $"conflict {ConflictSlug} on {ConflictPath}";
}

/// <summary>
/// A rebaseline's outcome (docs/design/rebaselining.md): the changes upstream already has, which are retired, and
/// either the stack on the new upstream or the change it stopped on.
/// </summary>
public sealed record RebaselineResult(ImmutableArray<string> Retired, ChangeStack? Stack, string? StoppedSlug, string? StoppedPath);
