using System.CommandLine;

namespace Oxbow.Commands.Status;

/// <summary><c>oxbow status</c>: what it takes. <see cref="StatusHandler"/> runs it.</summary>
internal static class StatusOptions
{
    public static Command Create(Terminal terminal)
    {
        var options = new StackOptions();
        var command = new Command("status", "List the stack's changes in commit order, with their records and pending fixups.")
        {
            options.Repo, options.Upstream, options.Prefix, options.Head, options.Json,
        };
        command.SetAction(parse => StatusHandler.Run(parse, options, terminal));
        return command;
    }
}
