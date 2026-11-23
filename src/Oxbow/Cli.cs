// Cli is the one hand-written file that touches System.CommandLine: it parses, reports parse errors in Oxbow's
// form, and prints this assembly's version. The commands are DotMake declarations in Commands/.
#pragma warning disable RS0030
using System.CommandLine;
using System.CommandLine.Invocation;
using System.CommandLine.Parsing;
using System.Reflection;
using DotMake.CommandLine;
using Oxbow.Commands;
using Spectre.Console;

namespace Oxbow;

/// <summary>The <c>oxbow</c> command line: the <see cref="OxbowCommand"/> tree, parsed and run.</summary>
internal static class Cli
{
    /// <summary>The version printed by <c>oxbow --version</c>: the informational version of this assembly.</summary>
    public static string Version { get; } =
        typeof(Cli).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
        ?? "0.0.0";

    private const string PlainOption = "--plain";
    private const string RichOption = "--rich";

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
        return UsageError(console, result.Errors.Select(problem => problem.Message));
    }

    /// <summary>Writes each problem and where to find the usage, and returns the exit code for a usage error.</summary>
    public static int UsageError(IAnsiConsole console, IEnumerable<string> problems)
    {
        foreach (var problem in problems)
        {
            console.MarkupLineInterpolated($"[red]error:[/] {problem}");
        }

        console.MarkupLine("Run [bold]oxbow --help[/] for usage.");
        return 1;
    }

    private static RootCommand Create(Terminal terminal)
    {
        var context = new CliBindingContext();
        CliCommandBuilder.Get<OxbowCommand>().BuildWithHierarchy(context, out var root);

        // DotMake makes the root with its parameterless constructor; this one runs in the terminal given.
        context.CreatorMap[typeof(OxbowCommand)] = () => new OxbowCommand(terminal);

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

        return root;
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
