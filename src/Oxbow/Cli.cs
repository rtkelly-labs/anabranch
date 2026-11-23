using System.CommandLine;
using System.CommandLine.Help;
using System.CommandLine.Invocation;
using System.CommandLine.Parsing;
using System.Reflection;
using Oxbow.Commands.Check;
using Oxbow.Commands.Status;
using Spectre.Console;

namespace Oxbow;

/// <summary>The <c>oxbow</c> command line. Its commands so far: <c>--version</c>, <c>fold</c>, <c>check</c> and <c>status</c>.</summary>
internal static class Cli
{
    /// <summary>The version printed by <c>oxbow --version</c>: the informational version of this assembly.</summary>
    public static string Version { get; } =
        typeof(Cli).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
        ?? "0.0.0";

    private const string PlainOption = "--plain";
    private const string RichOption = "--rich";

    public static RootCommand Create(Terminal terminal)
    {
        var root = new RootCommand("Keep a fork as upstream plus a stack of recorded changes.")
        {
            new Option<bool>(PlainOption)
            {
                Description = "Plain output, for agents and scripts. The default under an agent, in CI or in a pipe.",
                Recursive = true,
            },
            new Option<bool>(RichOption)
            {
                Description = "Styled output, even where plain output is the default.",
                Recursive = true,
            },
        };

        // The default reads the entry assembly, which is the test host under test; print this assembly's version.
        var version = root.Options.OfType<VersionOption>().Single();
        version.Action = new PrintVersionAction();

        // The default refuses --version beside any other option; agents pass --plain everywhere, so allow the
        // output options.
        version.Validators.Clear();
        root.Validators.Add(command =>
        {
            if (command.GetResult(version) is not { Implicit: false })
            {
                return;
            }

            var others = command.Children.OfType<OptionResult>().Any(result =>
                !result.Implicit && result.Option != version && result.Option.Name is not (PlainOption or RichOption));
            if (others || command.Tokens.Count > 0)
            {
                command.AddError("--version cannot be combined with other arguments.");
            }
        });

        root.Subcommands.Add(FoldCommands.Fold(terminal));
        root.Subcommands.Add(FoldCommands.MergeDriver());
        root.Subcommands.Add(CheckOptions.Create(terminal));
        root.Subcommands.Add(StatusOptions.Create(terminal));

        // With no command, show the help rather than an error.
        root.SetAction(result => new HelpAction().Invoke(result));
        return root;
    }

    public static int Run(string[] args, TextWriter output, TextWriter error, Terminal terminal)
    {
        var result = Create(terminal).Parse(args);
        if (result.Errors.Count == 0)
        {
            return result.Invoke(new InvocationConfiguration { Output = output, Error = error });
        }

        var plain = result.GetValue<bool>(PlainOption);
        var rich = result.GetValue<bool>(RichOption);
        var console = Output.Console(error, Output.Choose(plain, rich, terminal.Environment, terminal.ErrorRedirected));
        foreach (var problem in result.Errors)
        {
            console.MarkupLineInterpolated($"[red]error:[/] {problem.Message}");
        }

        console.MarkupLine("Run [bold]oxbow --help[/] for usage.");
        return 1;
    }

    private sealed class PrintVersionAction : SynchronousCommandLineAction
    {
        public override int Invoke(ParseResult parseResult)
        {
            parseResult.InvocationConfiguration.Output.WriteLine(Version);
            return 0;
        }
    }
}
