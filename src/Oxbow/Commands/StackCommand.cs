using DotMake.CommandLine;
using Oxbow.Core;
using Oxbow.Core.Git;
using Oxbow.Core.Stack;
using Spectre.Console;

namespace Oxbow.Commands;

/// <summary>
/// The options every stack command takes until <c>oxbow.toml</c> is read: they make one <see cref="StackSettings"/>.
/// A stack command inherits them.
/// </summary>
internal abstract class StackCommand
{
    /// <summary>The root, bound by DotMake: the output options and the terminal.</summary>
    public OxbowCommand Root { get; set; } = null!;

    [CliOption(Description = "The fork's working tree. Defaults to the current directory.")]
    public string Repo { get; set; } = ".";

    [CliOption(
        Description = "Upstream's branch or commit. The stack starts where the head leaves it: merge-base(head, upstream).",
        Required = true)]
    public string Upstream { get; set; } = "";

    [CliOption(
        Description = "The word that starts each change's subject, as in <prefix>(<slug>): <title>.",
        Required = true)]
    public string Prefix { get; set; } = "";

    [CliOption(Description = "The stack to read. Defaults to HEAD.")]
    public string Head { get; set; } = "HEAD";

    [CliOption(Description = "Write the result as JSON, for scripts and agents.")]
    public bool Json { get; set; }

    public StackSettings Settings => new(Upstream, Prefix) { Head = Head };

    /// <summary>Reads the stack, or writes why it cannot and returns null: the command then exits 2.</summary>
    public StackSnapshot? Load(CliContext context)
    {
        try
        {
            return StackSnapshot.Load(new GitStackSource(new GitRepository(Repo)), Settings);
        }
        catch (Exception e) when (e is OxbowException or GitException)
        {
            Root.ErrorConsole(context).MarkupLineInterpolated($"[red]error:[/] {e.Message}");
            return null;
        }
    }
}
