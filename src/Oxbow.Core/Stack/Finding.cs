namespace Oxbow.Core.Stack;

/// <summary>A problem fails the check; a notice does not.</summary>
public enum FindingSeverity
{
    Problem,
    Notice,
}

/// <summary>One thing the check found. <see cref="Code"/> is stable: scripts and the JSON output rely on it.</summary>
public sealed record Finding(FindingSeverity Severity, string Code, string Message, string? Slug = null, string? Commit = null)
{
    public bool IsProblem => Severity == FindingSeverity.Problem;

    public override string ToString() => $"{(IsProblem ? "problem" : "notice")} [{Code}] {Message}";
}

/// <summary>The finding codes. Each one is named in the design's table, and has a test.</summary>
public static class FindingCode
{
    public const string MergeCommit = "merge-commit";
    public const string RecordInvalid = "record-invalid";
    public const string RecordName = "record-name";
    public const string NotAChange = "not-a-change";
    public const string FixupOrphan = "fixup-orphan";
    public const string FixupPending = "fixup-pending";
    public const string DuplicateChange = "duplicate-change";
    public const string NoRecord = "no-record";
    public const string RecordNotInCommit = "record-not-in-commit";
    public const string NoCommit = "no-commit";
    public const string UnknownDependency = "unknown-dependency";
    public const string DependencyCycle = "dependency-cycle";
    public const string OutOfOrder = "out-of-order";
    public const string AdditionTouchesUpstream = "addition-touches-upstream";
}
