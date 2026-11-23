using DotMake.CommandLine;
using Spectre.Console;

namespace Oxbow.Commands;

/// <summary>
/// <c>oxbow</c>: the root every command hangs from. It holds the output options, which every command takes, and the
/// <see cref="Terminal"/> the command runs in. With no command it shows the help.
/// </summary>
[CliCommand(
    Description = "Keep a fork as upstream plus a stack of recorded changes.",
    ShortFormAutoGenerate = CliNameAutoGenerate.None)]
internal sealed class OxbowCommand
{
    /// <summary>DotMake's default; <see cref="Cli"/> gives the root the terminal it runs in instead.</summary>
    public OxbowCommand()
        : this(Terminal.Current)
    {
    }

    public OxbowCommand(Terminal terminal) => Terminal = terminal;

    public Terminal Terminal { get; }

    [CliOption(
        Description = "Plain output, for agents and scripts. The default under an agent, in CI or in a pipe.",
        Recursive = true)]
    public bool Plain { get; set; }

    [CliOption(Description = "Styled output, even where plain output is the default.", Recursive = true)]
    public bool Rich { get; set; }

    /// <summary>The console for the command's result, styled or plain by decision 23.</summary>
    public IAnsiConsole OutputConsole(CliContext context) =>
        Output.Console(context.Output, Output.Choose(Plain, Rich, Terminal.Environment, Terminal.OutputRedirected));

    /// <summary>The console for errors.</summary>
    public IAnsiConsole ErrorConsole(CliContext context) =>
        Output.Console(context.Error, Output.Choose(Plain, Rich, Terminal.Environment, Terminal.ErrorRedirected));
}
