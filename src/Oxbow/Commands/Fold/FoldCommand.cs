using DotMake.CommandLine;
using Oxbow.Core;
using Oxbow.Core.Folding;
using Oxbow.Core.Git;
using Oxbow.Core.Merging;
using Spectre.Console;

namespace Oxbow.Commands.Fold;

/// <summary><c>oxbow fold</c>: folds fixup!, squash! and amend! commits into the changes they name.</summary>
[CliCommand(
    Name = "fold",
    Description = "Fold fixup!, squash! and amend! commits into the changes they name, on the same base.",
    Parent = typeof(OxbowCommand))]
internal sealed class FoldCommand
{
    /// <summary>The root, bound by DotMake: the output options and the terminal.</summary>
    public OxbowCommand Root { get; set; } = null!;

    [CliOption(
        Description = "The stack's base: the commit the changes sit on. It stays; only the commits above it are rewritten.",
        Required = false)]
    public string? Onto { get; set; }

    [CliOption(
        Description = "Merge a file by a strategy instead of by lines, as <path>=keyed-lines:values=<field>,... "
            + "Repeatable. The designed home for these is [[merge]] in oxbow.toml.",
        Required = false,
        AllowMultipleArgumentsPerToken = false)]
    public string[] Merge { get; set; } = [];

    [CliOption(Description = "The fork's working tree. Defaults to the current directory.")]
    public string Repo { get; set; } = ".";

    [CliOption(Description = "Resume a fold that stopped, once its conflicts are resolved and added.")]
    public bool Continue { get; set; }

    [CliOption(Description = "Give up a fold that stopped and put the branch back.")]
    public bool Abort { get; set; }

    public int Run(CliContext context)
    {
        if (Problems().ToList() is { Count: > 0 } problems)
        {
            return Cli.UsageError(Root.ErrorConsole(context), problems);
        }

        var console = Root.OutputConsole(context);
        var git = new GitRepository(Repo);
        try
        {
            if (Abort)
            {
                Core.Folding.Fold.Abort(git);
                console.MarkupLine("Fold aborted: the branch is back where it was.");
                return 0;
            }

            var result = Continue
                ? Core.Folding.Fold.Continue(git, DriverCommand())
                : Core.Folding.Fold.Start(git, new FoldOptions(Onto!, [.. Merge.Select(MergeRule.Parse)], DriverCommand()));
            return Report(console, result);
        }
        catch (Exception e) when (e is OxbowException or FormatException or GitException)
        {
            Root.ErrorConsole(context).MarkupLineInterpolated($"[red]error:[/] {e.Message}");
            return 1;
        }
    }

    /// <summary>What is wrong with the options together: <c>--onto</c> starts a fold, and the others resume one.</summary>
    private IEnumerable<string> Problems()
    {
        var resuming = Continue || Abort;
        if (resuming && Onto is not null)
        {
            yield return "--onto starts a fold; --continue and --abort resume one.";
        }
        else if (!resuming && Onto is null)
        {
            yield return "--onto is required to start a fold.";
        }

        if (Continue && Abort)
        {
            yield return "--continue and --abort cannot be combined.";
        }
    }

    private static int Report(IAnsiConsole console, FoldResult result)
    {
        if (result.Stopped is { } stop)
        {
            console.MarkupLineInterpolated($"[yellow]Fold stopped[/] replaying {Short(stop.Commit)} {stop.Subject ?? ""}");
            foreach (var file in stop.Files)
            {
                console.MarkupLineInterpolated($"  conflict: {file}");
            }

            if (stop.Message.Length > 0)
            {
                console.WriteLine(stop.Message);
            }

            console.MarkupLine("Resolve and [bold]git add[/] the files, then run [bold]oxbow fold --continue[/]; or [bold]oxbow fold --abort[/].");
            return 1;
        }

        console.MarkupLineInterpolated($"Folded {result.Folded} commits: {Short(result.Before)} -> {Short(result.After)}.");
        if (result.Left > 0)
        {
            console.MarkupLineInterpolated($"[yellow]{result.Left} fixups name no change in the stack and were left as they are.[/]");
        }

        if (!result.TreeKept)
        {
            console.MarkupLineInterpolated($"[red]The final tree changed[/]: compare with git diff {Short(result.Before)} HEAD; the old head is {result.Before}.");
            return 1;
        }

        console.MarkupLine("The final tree is unchanged.");
        return 0;
    }

    private static string Short(string? commit) => commit is { Length: > 12 } ? commit[..12] : commit ?? "?";

    // How git runs this same oxbow: the native binary or dotnet tool shim directly, or oxbow.dll through dotnet
    // when it is hosted (dotnet run, and the tests).
    private static List<string> DriverCommand()
    {
        var process = Environment.ProcessPath;
        if (process != null && System.IO.Path.GetFileNameWithoutExtension(process) == "oxbow")
        {
            return [process];
        }

        var dll = System.IO.Path.Combine(AppContext.BaseDirectory, "oxbow.dll");
        if (!File.Exists(dll))
        {
            throw new OxbowException($"cannot find the oxbow command to run as the merge driver (looked for {dll})");
        }

        return [process != null && System.IO.Path.GetFileNameWithoutExtension(process) == "dotnet" ? process : "dotnet", dll];
    }
}
