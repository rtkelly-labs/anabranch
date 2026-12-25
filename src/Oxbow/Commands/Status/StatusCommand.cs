using DotMake.CommandLine;

namespace Oxbow.Commands.Status;

/// <summary><c>oxbow status</c>: what it takes. <see cref="StatusHandler"/> runs it.</summary>
[CliCommand(
    Name = "status",
    Description = "List the stack's changes in commit order, with their records and pending fixups.",
    Parent = typeof(OxbowCommand))]
internal sealed class StatusCommand : StackCommand
{
    public int Run(CliContext context) => StatusHandler.Run(this, context);
}
