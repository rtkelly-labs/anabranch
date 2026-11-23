using System.CommandLine;
using Oxbow.Core.Stack;
using Spectre.Console;

namespace Oxbow.Commands.Check;

/// <summary>Runs <c>oxbow check</c>: loads the stack, runs the rules, and reports what they found.</summary>
internal static class CheckHandler
{
    public static int Run(ParseResult parse, StackOptions options, Terminal terminal)
    {
        if (options.Load(parse, terminal) is not { } snapshot)
        {
            return ExitCode.CouldNotRun;
        }

        var findings = StackRules.Check(snapshot);
        var ok = !findings.Any(finding => finding.IsProblem);
        if (parse.GetValue(options.Json))
        {
            WriteJson(parse.InvocationConfiguration.Output, snapshot, findings, ok);
        }
        else
        {
            WritePlain(StackOptions.OutputConsole(parse, terminal), snapshot, findings);
        }

        return ok ? ExitCode.Ok : ExitCode.Problems;
    }

    /// <summary>Problems, then notices, then the verdict.</summary>
    private static void WritePlain(IAnsiConsole console, StackSnapshot snapshot, IReadOnlyList<Finding> findings)
    {
        foreach (var finding in findings.Where(finding => finding.IsProblem))
        {
            console.MarkupLineInterpolated($"[red]problem[/] [[{finding.Code}]] {finding.Message}");
        }

        foreach (var finding in findings.Where(finding => !finding.IsProblem))
        {
            console.MarkupLineInterpolated($"[yellow]notice[/] [[{finding.Code}]] {finding.Message}");
        }

        var problems = findings.Count(finding => finding.IsProblem);
        if (problems == 0)
        {
            console.MarkupLineInterpolated($"[green]ok:[/] {Changes(snapshot)} changes on {JsonOutput.Short(snapshot.Base)} ({snapshot.Settings.Upstream})");
        }
        else
        {
            console.MarkupLineInterpolated($"[red]{problems} {(problems == 1 ? "problem" : "problems")}[/]");
        }
    }

    private static void WriteJson(TextWriter output, StackSnapshot snapshot, IReadOnlyList<Finding> findings, bool ok)
    {
        JsonOutput.Write(output, json =>
        {
            json.WriteStartObject();
            json.WriteBoolean("ok", ok);
            json.WriteString("base", snapshot.Base);
            json.WriteString("upstream", snapshot.Upstream);
            json.WriteString("head", snapshot.Head);
            json.WriteNumber("changes", Changes(snapshot));
            json.WriteStartArray("findings");
            foreach (var finding in findings)
            {
                json.WriteStartObject();
                json.WriteString("severity", finding.IsProblem ? "problem" : "notice");
                json.WriteString("code", finding.Code);
                json.WriteStringOrNull("slug", finding.Slug);
                json.WriteStringOrNull("commit", finding.Commit);
                json.WriteString("message", finding.Message);
                json.WriteEndObject();
            }

            json.WriteEndArray();
            json.WriteEndObject();
        });
    }

    private static int Changes(StackSnapshot snapshot) =>
        snapshot.Commits.Select(snapshot.SubjectOf).OfType<ChangeSubject>().Select(change => change.Slug).Distinct(StringComparer.Ordinal).Count();
}
