namespace Oxbow.Commands;

/// <summary>What the stack commands return. <c>oxbow fold</c> keeps #22's codes for now.</summary>
internal static class ExitCode
{
    /// <summary>Done; notices are allowed.</summary>
    public const int Ok = 0;

    /// <summary>The stack has problems.</summary>
    public const int Problems = 1;

    /// <summary>The command could not run: a bad ref, not a repository, or a failed invariant.</summary>
    public const int CouldNotRun = 2;

    /// <summary>Stopped for a decision, such as a conflict.</summary>
    public const int Stopped = 3;
}
