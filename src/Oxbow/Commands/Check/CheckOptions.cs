using System.CommandLine;

namespace Oxbow.Commands.Check;

/// <summary><c>oxbow check</c>: what it takes. <see cref="CheckHandler"/> runs it.</summary>
internal static class CheckOptions
{
    public static Command Create(Terminal terminal)
    {
        var options = new StackOptions();
        var command = new Command("check", "Prove the stack: every commit is a recorded change, in the derived order.")
        {
            options.Repo, options.Upstream, options.Prefix, options.Head, options.Json,
        };
        command.SetAction(parse => CheckHandler.Run(parse, options, terminal));
        return command;
    }
}
