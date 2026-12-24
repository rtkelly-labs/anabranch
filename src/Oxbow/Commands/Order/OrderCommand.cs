using DotMake.CommandLine;
using Oxbow.Core;
using Oxbow.Core.Git;
using Oxbow.Core.Merging;
using Oxbow.Core.Ordering;
using Oxbow.Core.Stack;
using Spectre.Console;

namespace Oxbow.Commands.Order;

/// <summary>
/// <c>oxbow order</c>: puts the changes in the derived order, on the same base. Its stack options are not
/// required, as <see cref="StackCommand"/>'s are, because <c>--continue</c> and <c>--abort</c> resume an order
/// without them.
/// </summary>
[CliCommand(
    Name = "order",
    Description = "Put the changes in the order their records derive, on the same base. The stack is backed up first.",
    Parent = typeof(OxbowCommand))]
internal sealed class OrderCommand
{
    /// <summary>The root, bound by DotMake: the output options and the terminal.</summary>
    public OxbowCommand Root { get; set; } = null!;

    [CliOption(Description = "The fork's working tree. Defaults to the current directory.")]
    public string Repo { get; set; } = ".";

    [CliOption(
        Description = "Upstream's branch or commit. The stack starts where HEAD leaves it: merge-base(HEAD, upstream).",
        Required = false)]
    public string? Upstream { get; set; }

    [CliOption(Description = "The word that starts each change's subject, as in <prefix>(<slug>): <title>.", Required = false)]
    public string? Prefix { get; set; }

    [CliOption(
        Description = "Merge a file by a strategy instead of by lines, as <path>=keyed-lines:values=<field>,... Repeatable.",
        Required = false,
        AllowMultipleArgumentsPerToken = false)]
    public string[] Merge { get; set; } = [];

    [CliOption(Description = "Resume an order that stopped, once its conflicts are resolved and added.")]
    public bool Continue { get; set; }

    [CliOption(Description = "Give up an order that stopped and put the branch back.")]
    public bool Abort { get; set; }

    [CliOption(Description = "Write the result as JSON, for scripts and agents.")]
    public bool Json { get; set; }

    public int Run(CliContext context)
    {
        if (Problems().ToList() is { Count: > 0 } problems)
        {
            return Cli.UsageError(Root.ErrorConsole(context), problems);
        }

        var git = new GitRepository(Repo);
        OrderResult result;
        try
        {
            if (Abort)
            {
                Core.Ordering.Order.Abort(git);
                Root.OutputConsole(context).MarkupLine("Order aborted: the branch is back where it was.");
                return ExitCode.Ok;
            }

            result = Continue
                ? Core.Ordering.Order.Continue(git, OxbowProcess.Command())
                : Core.Ordering.Order.Start(git, new OrderOptions(
                    new StackSettings(Upstream!, Prefix!),
                    [.. Merge.Select(MergeRule.Parse)],
                    OxbowProcess.Command(),
                    TimeProvider.System));
        }
        catch (Exception e) when (e is OxbowException or FormatException or GitException)
        {
            Root.ErrorConsole(context).MarkupLineInterpolated($"[red]error:[/] {e.Message}");
            return ExitCode.CouldNotRun;
        }

        if (Json)
        {
            WriteJson(context.Output, result);
        }
        else
        {
            WritePlain(Root.OutputConsole(context), result);
        }

        return result.Outcome switch
        {
            OrderOutcome.Blocked => ExitCode.Problems,
            OrderOutcome.Stopped => ExitCode.Stopped,
            OrderOutcome.TreeChanged => ExitCode.CouldNotRun,
            _ => ExitCode.Ok,
        };
    }

    /// <summary>What is wrong with the options together: the stack options start an order, and the others resume one.</summary>
    private IEnumerable<string> Problems()
    {
        var resuming = Continue || Abort;
        if (resuming && (Upstream is not null || Prefix is not null || Merge.Length > 0))
        {
            yield return "--upstream, --prefix and --merge start an order; --continue and --abort resume one.";
        }
        else if (!resuming)
        {
            if (Upstream is null)
            {
                yield return "--upstream is required to start an order.";
            }

            if (Prefix is null)
            {
                yield return "--prefix is required to start an order.";
            }
        }

        if (Continue && Abort)
        {
            yield return "--continue and --abort cannot be combined.";
        }
    }

    private static void WritePlain(IAnsiConsole console, OrderResult result)
    {
        switch (result.Outcome)
        {
            case OrderOutcome.Blocked:
                foreach (var finding in result.Blocking)
                {
                    console.MarkupLineInterpolated($"[red]problem[/] [[{finding.Code}]] {finding.Message}");
                }

                console.MarkupLine(result.Blocking.Any(finding => finding.Code == FindingCode.FixupPending)
                    ? "Nothing was rewritten. Run [bold]oxbow fold[/] first, then fix anything else [bold]oxbow check[/] reports."
                    : "Nothing was rewritten. Fix what [bold]oxbow check[/] reports first.");
                break;
            case OrderOutcome.InOrder:
                console.MarkupLine("[green]ok:[/] the changes are already in the derived order. Nothing was rewritten.");
                break;
            case OrderOutcome.Ordered:
                console.MarkupLineInterpolated($"Moved: {string.Join(", ", result.Moved)}.");
                console.MarkupLineInterpolated($"Ordered: {JsonOutput.Short(result.Before)} -> {JsonOutput.Short(result.After)}. The final tree is unchanged.");
                console.MarkupLineInterpolated($"The old stack is {result.Backup}.");
                break;
            case OrderOutcome.Stopped:
                var stop = result.Stop!;
                console.MarkupLineInterpolated($"[yellow]Order stopped[/] replaying {JsonOutput.Short(stop.Commit ?? "?")} {stop.Subject ?? ""}");
                foreach (var file in stop.Files)
                {
                    console.MarkupLineInterpolated($"  conflict: {file}");
                }

                if (stop.Message.Length > 0)
                {
                    console.WriteLine(stop.Message);
                }

                console.MarkupLine("Resolve and [bold]git add[/] the files, then run [bold]oxbow order --continue[/]; or [bold]oxbow order --abort[/].");
                break;
            case OrderOutcome.TreeChanged:
                console.MarkupLineInterpolated($"[red]The final tree changed[/], so the branch is back at {JsonOutput.Short(result.Before)} ({result.Backup}). The replay was {result.After}.");
                break;
        }
    }

    private static void WriteJson(TextWriter output, OrderResult result)
    {
        JsonOutput.Write(output, json =>
        {
            json.WriteStartObject();
            json.WriteString("state", result.Outcome switch
            {
                OrderOutcome.Blocked => "blocked",
                OrderOutcome.InOrder => "unchanged",
                OrderOutcome.Ordered => "done",
                OrderOutcome.Stopped => "stopped",
                _ => "tree-changed",
            });
            json.WriteString("before", result.Before);
            json.WriteString("after", result.After);
            json.WriteStringOrNull("backup", result.Backup);
            json.WriteStrings("moved", result.Moved);
            json.WriteStartArray("blocking");
            foreach (var finding in result.Blocking)
            {
                json.WriteStartObject();
                json.WriteString("code", finding.Code);
                json.WriteStringOrNull("slug", finding.Slug);
                json.WriteString("message", finding.Message);
                json.WriteEndObject();
            }

            json.WriteEndArray();
            if (result.Stop is { } stop)
            {
                json.WriteStringOrNull("stopped_at", stop.Commit);
                json.WriteStrings("conflicts", stop.Files);
                json.WriteString("message", stop.Message);
            }

            json.WriteEndObject();
        });
    }
}
