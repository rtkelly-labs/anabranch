using DotMake.CommandLine;
using Oxbow.Core;
using Oxbow.Core.Adoption;
using Oxbow.Core.Git;
using Spectre.Console;

namespace Oxbow.Commands.AdoptRecords;

/// <summary>
/// <c>oxbow adopt-records</c>: moves a numbered stack, like Lake.Stack's, onto slugs. It rewrites every commit's
/// records and subject, leaves the code untouched, and backs the old stack up first.
/// </summary>
[CliCommand(
    Name = "adopt-records",
    Description = "Move a numbered stack onto slugs: rewrite every record and subject, leave the code untouched. The stack is backed up first.",
    Parent = typeof(OxbowCommand))]
internal sealed class AdoptRecordsCommand
{
    /// <summary>The root, bound by DotMake: the output options and the terminal.</summary>
    public OxbowCommand Root { get; set; } = null!;

    [CliOption(Description = "The fork's working tree. Defaults to the current directory.")]
    public string Repo { get; set; } = ".";

    [CliOption(Description = "Upstream's branch or commit. The stack starts where HEAD leaves it: merge-base(HEAD, upstream).", Required = true)]
    public string Upstream { get; set; } = "";

    [CliOption(Description = "The word before the number in the old subjects, as in lake(0001): <title>.", Required = true)]
    public string FromPrefix { get; set; } = "";

    [CliOption(Description = "Where the numbered records are, from the repository root, as in docs/changes.", Required = true)]
    public string FromDir { get; set; } = "";

    [CliOption(Description = "The map: one line per change, NNNN<TAB>slug<TAB>group, where the group may be empty.", Required = true)]
    public string Map { get; set; } = "";

    [CliOption(Description = "The word the new subjects start with. Defaults to --from-prefix.", Required = false)]
    public string? Prefix { get; set; }

    [CliOption(Description = "Write the result as JSON, for scripts and agents.")]
    public bool Json { get; set; }

    public int Run(CliContext context)
    {
        AdoptionResult result;
        try
        {
            var (map, problems) = AdoptionMap.Parse(File.ReadAllText(Map));
            if (map is null)
            {
                throw new OxbowException($"the map {Map} cannot be read: {string.Join("; ", problems)}");
            }

            result = RecordAdoption.Run(
                new GitRepository(Repo),
                new AdoptionOptions(Upstream, FromPrefix, FromDir, map, Prefix ?? FromPrefix, TimeProvider.System));
        }
        catch (Exception e) when (e is OxbowException or GitException or IOException or UnauthorizedAccessException)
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
            WritePlain(Root.OutputConsole(context), result, FromDir.Trim('/'));
        }

        return result.Problems.Count > 0 ? ExitCode.Problems : ExitCode.Ok;
    }

    private static void WritePlain(IAnsiConsole console, AdoptionResult result, string from)
    {
        foreach (var entry in result.Applied)
        {
            console.MarkupLineInterpolated($"{entry.Number:D4} -> {entry.Slug}{(entry.Group is { } group ? $" ({group})" : "")}");
        }

        foreach (var field in result.Dropped)
        {
            console.MarkupLineInterpolated($"[yellow]dropped[/] {field.Field}: {field.Value} from {field.Slug}");
        }

        console.MarkupLineInterpolated($"Adopted: {JsonOutput.Short(result.Before)} -> {JsonOutput.Short(result.After)}. Only the records under {from} and changes moved.");
        console.MarkupLineInterpolated($"The old stack is {result.Backup}.");
        foreach (var finding in result.Problems)
        {
            console.MarkupLineInterpolated($"[red]problem[/] [[{finding.Code}]] {finding.Message}");
        }

        if (result.Problems.Count > 0)
        {
            console.MarkupLine("Fix what [bold]oxbow check[/] reports, then run [bold]oxbow order[/].");
        }
        else
        {
            console.MarkupLine(result.NeedsOrder
                ? "Next: run [bold]oxbow order[/] to put the changes in the derived order."
                : "[green]ok:[/] the changes are already in the derived order.");
        }
    }

    private static void WriteJson(TextWriter output, AdoptionResult result)
    {
        JsonOutput.Write(output, json =>
        {
            json.WriteStartObject();
            json.WriteBoolean("ok", result.Problems.Count == 0);
            json.WriteString("before", result.Before);
            json.WriteString("after", result.After);
            json.WriteString("backup", result.Backup);
            json.WriteStartArray("mapping");
            foreach (var entry in result.Applied)
            {
                json.WriteStartObject();
                json.WriteNumber("number", entry.Number);
                json.WriteString("slug", entry.Slug);
                json.WriteStringOrNull("group", entry.Group);
                json.WriteEndObject();
            }

            json.WriteEndArray();
            json.WriteStartArray("dropped");
            foreach (var field in result.Dropped)
            {
                json.WriteStartObject();
                json.WriteString("slug", field.Slug);
                json.WriteString("field", field.Field);
                json.WriteString("value", field.Value);
                json.WriteEndObject();
            }

            json.WriteEndArray();
            json.WriteStartArray("problems");
            foreach (var finding in result.Problems)
            {
                json.WriteStartObject();
                json.WriteString("code", finding.Code);
                json.WriteStringOrNull("slug", finding.Slug);
                json.WriteString("message", finding.Message);
                json.WriteEndObject();
            }

            json.WriteEndArray();
            json.WriteString("next", result.Problems.Count > 0 ? "check" : result.NeedsOrder ? "order" : "none");
            json.WriteEndObject();
        });
    }
}
