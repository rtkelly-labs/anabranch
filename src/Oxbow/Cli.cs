using System.CommandLine;
using System.CommandLine.Help;
using System.CommandLine.Invocation;
using System.Reflection;

namespace Oxbow;

/// <summary>The <c>oxbow</c> command line. <c>--version</c> is its only command so far.</summary>
internal static class Cli
{
    /// <summary>The version printed by <c>oxbow --version</c>: the informational version of this assembly.</summary>
    public static string Version { get; } =
        typeof(Cli).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
        ?? "0.0.0";

    public static RootCommand Create()
    {
        var root = new RootCommand("Keep a fork as upstream plus a stack of recorded changes.");

        // The default reads the entry assembly, which is the test host under test; print this assembly's version.
        var version = root.Options.OfType<VersionOption>().Single();
        version.Action = new PrintVersionAction();

        // With no command, show the help rather than an error.
        root.SetAction(result => new HelpAction().Invoke(result));
        return root;
    }

    public static int Run(string[] args, TextWriter output, TextWriter error) =>
        Create().Parse(args).Invoke(new InvocationConfiguration { Output = output, Error = error });

    private sealed class PrintVersionAction : SynchronousCommandLineAction
    {
        public override int Invoke(ParseResult parseResult)
        {
            parseResult.InvocationConfiguration.Output.WriteLine(Version);
            return 0;
        }
    }
}
