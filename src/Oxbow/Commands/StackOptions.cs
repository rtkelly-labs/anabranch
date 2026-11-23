using System.CommandLine;
using Oxbow.Core;
using Oxbow.Core.Git;
using Oxbow.Core.Stack;
using Spectre.Console;

namespace Oxbow.Commands;

/// <summary>
/// The options every stack command takes until <c>oxbow.toml</c> is read: they make one <see cref="StackSettings"/>.
/// Each command adds the ones it needs.
/// </summary>
internal sealed class StackOptions
{
    public Option<string> Repo { get; } = new("--repo")
    {
        Description = "The fork's working tree. Defaults to the current directory.",
        DefaultValueFactory = _ => ".",
    };

    public Option<string> Upstream { get; } = new("--upstream")
    {
        Description = "Upstream's branch or commit. The stack starts where the head leaves it: merge-base(head, upstream).",
        Required = true,
    };

    public Option<string> Prefix { get; } = new("--prefix")
    {
        Description = "The word that starts each change's subject, as in <prefix>(<slug>): <title>.",
        Required = true,
    };

    public Option<string> Head { get; } = new("--head")
    {
        Description = "The stack to read. Defaults to HEAD.",
        DefaultValueFactory = _ => "HEAD",
    };

    public Option<bool> Json { get; } = new("--json")
    {
        Description = "Write the result as JSON, for scripts and agents.",
    };

    public StackSettings Settings(ParseResult parse) =>
        new(parse.GetValue(Upstream)!, parse.GetValue(Prefix)!) { Head = parse.GetValue(Head)! };

    /// <summary>Reads the stack, or writes why it cannot and returns null: the command then exits 2.</summary>
    public StackSnapshot? Load(ParseResult parse, Terminal terminal)
    {
        try
        {
            return StackSnapshot.Load(new GitStackSource(new GitRepository(parse.GetValue(Repo)!)), Settings(parse));
        }
        catch (Exception e) when (e is OxbowException or GitException)
        {
            ErrorConsole(parse, terminal).MarkupLineInterpolated($"[red]error:[/] {e.Message}");
            return null;
        }
    }

    /// <summary>The console for the command's result, styled or plain by decision 23.</summary>
    public static IAnsiConsole OutputConsole(ParseResult parse, Terminal terminal) =>
        Console(parse, parse.InvocationConfiguration.Output, terminal.OutputRedirected, terminal);

    /// <summary>The console for errors.</summary>
    public static IAnsiConsole ErrorConsole(ParseResult parse, Terminal terminal) =>
        Console(parse, parse.InvocationConfiguration.Error, terminal.ErrorRedirected, terminal);

    private static IAnsiConsole Console(ParseResult parse, TextWriter writer, bool redirected, Terminal terminal) =>
        Output.Console(writer, Output.Choose(parse.GetValue<bool>("--plain"), parse.GetValue<bool>("--rich"), terminal.Environment, redirected));
}
