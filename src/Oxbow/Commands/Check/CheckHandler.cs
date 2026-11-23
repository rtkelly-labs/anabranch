using System.CommandLine;
using System.Text.Json;
using Oxbow.Core;
using Oxbow.Core.Git;
using Oxbow.Core.Stack;
using Spectre.Console;

namespace Oxbow.Commands.Check;

/// <summary>Runs <c>oxbow check</c>: loads the stack, runs the rules, and reports what they found.</summary>
internal static class CheckHandler
{
    public static int Run(ParseResult parse, StackOptions options, Terminal terminal)
    {
        StackSnapshot snapshot;
        try
        {
            snapshot = StackSnapshot.Load(new GitStackSource(new GitRepository(parse.GetValue(options.Repo)!)), options.Settings(parse));
        }
        catch (Exception e) when (e is OxbowException or GitException)
        {
            StackOptions.ErrorConsole(parse, terminal).MarkupLineInterpolated($"[red]error:[/] {e.Message}");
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
            console.MarkupLineInterpolated($"[green]ok:[/] {Changes(snapshot)} changes on {Short(snapshot.Base)} ({snapshot.Settings.Upstream})");
        }
        else
        {
            console.MarkupLineInterpolated($"[red]{problems} {(problems == 1 ? "problem" : "problems")}[/]");
        }
    }

    private static void WriteJson(TextWriter output, StackSnapshot snapshot, IReadOnlyList<Finding> findings, bool ok)
    {
        using var stream = new MemoryStream();
        using (var json = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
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
                WriteStringOrNull(json, "slug", finding.Slug);
                WriteStringOrNull(json, "commit", finding.Commit);
                json.WriteString("message", finding.Message);
                json.WriteEndObject();
            }

            json.WriteEndArray();
            json.WriteEndObject();
        }

        output.WriteLine(System.Text.Encoding.UTF8.GetString(stream.ToArray()));
    }

    private static void WriteStringOrNull(Utf8JsonWriter json, string name, string? value)
    {
        if (value is null)
        {
            json.WriteNull(name);
        }
        else
        {
            json.WriteString(name, value);
        }
    }

    private static int Changes(StackSnapshot snapshot) =>
        snapshot.Commits.Select(snapshot.SubjectOf).OfType<ChangeSubject>().Select(change => change.Slug).Distinct(StringComparer.Ordinal).Count();

    private static string Short(string sha) => sha.Length > 10 ? sha[..10] : sha;
}
