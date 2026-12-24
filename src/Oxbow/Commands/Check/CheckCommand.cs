using DotMake.CommandLine;

namespace Oxbow.Commands.Check;

/// <summary><c>oxbow check</c>: what it takes. <see cref="CheckHandler"/> runs it.</summary>
[CliCommand(
    Name = "check",
    Description = "Prove the stack: every commit is a recorded change, in the derived order.",
    Parent = typeof(OxbowCommand))]
internal sealed class CheckCommand : StackCommand
{
    public int Run(CliContext context) => CheckHandler.Run(this, context);
}
