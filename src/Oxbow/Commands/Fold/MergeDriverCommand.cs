using DotMake.CommandLine;

namespace Oxbow.Commands.Fold;

/// <summary><c>oxbow merge-driver</c>: hidden, and run by git during <c>oxbow fold</c> to merge one file by a strategy.</summary>
[CliCommand(
    Name = "merge-driver",
    Description = "Run by git during oxbow fold: merges one file by a strategy.",
    Hidden = true,
    Parent = typeof(OxbowCommand))]
internal sealed class MergeDriverCommand
{
    [CliArgument(Order = 0)]
    public string Strategy { get; set; } = "";

    [CliArgument(Order = 1)]
    public string Ancestor { get; set; } = "";

    [CliArgument(Order = 2)]
    public string Ours { get; set; } = "";

    [CliArgument(Order = 3)]
    public string Theirs { get; set; } = "";

    /// <summary>The file's path in the tree, for messages. git passes it as %P; without it, <see cref="Ours"/>.</summary>
    [CliArgument(Order = 4, Required = false)]
    public string Path { get; set; } = "";

    public int Run(CliContext context) =>
        Core.Merging.MergeDriver.Run(
            Strategy, Ancestor, Ours, Theirs, Path is { Length: > 0 } ? Path : Ours, context.Error) ? 0 : 1;
}
