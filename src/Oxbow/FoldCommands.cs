using System.CommandLine;
using Oxbow.Core;
using Oxbow.Core.Folding;
using Oxbow.Core.Git;
using Oxbow.Core.Merging;
using Spectre.Console;

namespace Oxbow;

/// <summary><c>oxbow fold</c>, and the hidden <c>oxbow merge-driver</c> git runs during one.</summary>
internal static class FoldCommands
{
    public static Command Fold(Terminal terminal)
    {
        var onto = new Option<string>("--onto")
        {
            Description = "The stack's base: the commit the changes sit on. It stays; only the commits above it are rewritten.",
        };
        var merge = new Option<string[]>("--merge")
        {
            Description = "Merge a file by a strategy instead of by lines, as <path>=keyed-lines:values=<field>,... "
                + "Repeatable. The designed home for these is [[merge]] in oxbow.toml.",
            AllowMultipleArgumentsPerToken = false,
        };
        var repo = new Option<string>("--repo")
        {
            Description = "The fork's working tree. Defaults to the current directory.",
            DefaultValueFactory = _ => ".",
        };
        var continueOption = new Option<bool>("--continue") { Description = "Resume a fold that stopped, once its conflicts are resolved and added." };
        var abort = new Option<bool>("--abort") { Description = "Give up a fold that stopped and put the branch back." };

        var command = new Command("fold", "Fold fixup!, squash! and amend! commits into the changes they name, on the same base.")
        {
            onto, merge, repo, continueOption, abort,
        };
        command.Validators.Add(result =>
        {
            var resuming = result.GetValue(continueOption) || result.GetValue(abort);
            if (resuming && result.GetResult(onto) is { Implicit: false })
            {
                result.AddError("--onto starts a fold; --continue and --abort resume one.");
            }
            else if (!resuming && result.GetResult(onto) is not { Implicit: false })
            {
                result.AddError("--onto is required to start a fold.");
            }

            if (result.GetValue(continueOption) && result.GetValue(abort))
            {
                result.AddError("--continue and --abort cannot be combined.");
            }
        });

        command.SetAction(parse =>
        {
            var console = Console(parse, parse.InvocationConfiguration.Output, terminal, terminal.OutputRedirected);
            var git = new GitRepository(parse.GetValue(repo)!);
            try
            {
                if (parse.GetValue(abort))
                {
                    Core.Folding.Fold.Abort(git);
                    console.MarkupLine("Fold aborted: the branch is back where it was.");
                    return 0;
                }

                var result = parse.GetValue(continueOption)
                    ? Core.Folding.Fold.Continue(git, DriverCommand())
                    : Core.Folding.Fold.Start(git, new FoldOptions(
                        parse.GetValue(onto)!,
                        [.. (parse.GetValue(merge) ?? []).Select(MergeRule.Parse)],
                        DriverCommand()));
                return Report(console, result);
            }
            catch (Exception e) when (e is OxbowException or FormatException or GitException)
            {
                Console(parse, parse.InvocationConfiguration.Error, terminal, terminal.ErrorRedirected).MarkupLineInterpolated($"[red]error:[/] {e.Message}");
                return 1;
            }
        });
        return command;
    }

    public static Command MergeDriver()
    {
        var strategy = new Argument<string>("strategy");
        var ancestor = new Argument<string>("ancestor");
        var ours = new Argument<string>("ours");
        var theirs = new Argument<string>("theirs");
        var path = new Argument<string>("path") { DefaultValueFactory = _ => "" };
        var command = new Command("merge-driver", "Run by git during oxbow fold: merges one file by a strategy.")
        {
            strategy, ancestor, ours, theirs, path,
        };
        command.Hidden = true;
        command.SetAction(parse =>
        {
            var file = parse.GetValue(path) is { Length: > 0 } p ? p : parse.GetValue(ours)!;
            return Core.Merging.MergeDriver.Run(
                parse.GetValue(strategy)!, parse.GetValue(ancestor)!, parse.GetValue(ours)!, parse.GetValue(theirs)!,
                file, parse.InvocationConfiguration.Error) ? 0 : 1;
        });
        return command;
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

    private static IAnsiConsole Console(ParseResult parse, TextWriter writer, Terminal terminal, bool redirected) =>
        Output.Console(writer, Output.Choose(parse.GetValue<bool>("--plain"), parse.GetValue<bool>("--rich"), terminal.Environment, redirected));

    // How git runs this same oxbow: the native binary or dotnet tool shim directly, or oxbow.dll through dotnet
    // when it is hosted (dotnet run, and the tests).
    private static List<string> DriverCommand()
    {
        var process = Environment.ProcessPath;
        if (process != null && Path.GetFileNameWithoutExtension(process) == "oxbow")
        {
            return [process];
        }

        var dll = Path.Combine(AppContext.BaseDirectory, "oxbow.dll");
        if (!File.Exists(dll))
        {
            throw new OxbowException($"cannot find the oxbow command to run as the merge driver (looked for {dll})");
        }

        return [process != null && Path.GetFileNameWithoutExtension(process) == "dotnet" ? process : "dotnet", dll];
    }
}
