using System.CommandLine;
using System.Globalization;
using Oxbow.Core.Records;
using Oxbow.Core.Stack;
using Spectre.Console;

namespace Oxbow.Commands.Status;

/// <summary>Runs <c>oxbow status</c>: one row for each change, in commit order. It reports; <c>check</c> judges.</summary>
internal static class StatusHandler
{
    private const string None = "-";

    private static readonly string[] Headings = ["#", "slug", "kind", "status", "group", "files", "title"];

    public static int Run(ParseResult parse, StackOptions options, Terminal terminal)
    {
        if (options.Load(parse, terminal) is not { } snapshot)
        {
            return ExitCode.CouldNotRun;
        }

        var rows = StackStatus.Rows(snapshot);
        if (parse.GetValue(options.Json))
        {
            WriteJson(parse.InvocationConfiguration.Output, snapshot, rows);
            return ExitCode.Ok;
        }

        var console = StackOptions.OutputConsole(parse, terminal);
        if (rows.Count == 0)
        {
            console.MarkupLineInterpolated($"No changes on {JsonOutput.Short(snapshot.Base)} ({snapshot.Settings.Upstream}).");
        }
        else if (console.Profile.Capabilities.Ansi)
        {
            WriteTable(console, rows);
        }
        else
        {
            WritePlain(console, rows);
        }

        return ExitCode.Ok;
    }

    private static string[] Cells(ChangeRow row) =>
    [
        row.Number == 0 ? None : row.Number.ToString(CultureInfo.InvariantCulture),
        row.Slug,
        row.Record is { } kind ? ChangeRecord.Text(kind.Kind) : None,
        row.Record is { } status ? ChangeRecord.Text(status.Status) : None,
        row.Record?.Group ?? None,
        row.Commit.Files.Count.ToString(CultureInfo.InvariantCulture),
        row.Record?.Title ?? None,
    ];

    /// <summary>Columns padded to line up, and each pending fixup indented under its change.</summary>
    private static void WritePlain(IAnsiConsole console, IReadOnlyList<ChangeRow> rows)
    {
        var cells = rows.Select(Cells).ToList();
        var widths = Headings.Select((heading, column) => cells.Max(row => row[column].Length)).Select((width, column) => Math.Max(width, Headings[column].Length)).ToArray();
        console.WriteLine(Line(Headings, widths));
        for (var i = 0; i < rows.Count; i++)
        {
            console.WriteLine(Line(cells[i], widths));
            foreach (var fixup in rows[i].Fixups)
            {
                console.WriteLine($"    pending {fixup.ShortSha} {fixup.Subject}");
            }
        }
    }

    private static string Line(string[] cells, int[] widths) =>
        string.Join("  ", cells.Select((cell, column) => column == cells.Length - 1 ? cell : cell.PadRight(widths[column]))).TrimEnd();

    private static void WriteTable(IAnsiConsole console, IReadOnlyList<ChangeRow> rows)
    {
        var table = new Table().Border(TableBorder.Rounded);
        foreach (var heading in Headings)
        {
            table.AddColumn(heading);
        }

        foreach (var row in rows)
        {
            table.AddRow(Cells(row).Select(cell => Markup.Escape(cell)).ToArray());
            foreach (var fixup in row.Fixups)
            {
                table.AddRow("", "", "", "", "", "", $"[yellow]pending[/] {Markup.Escape(fixup.ShortSha)} {Markup.Escape(fixup.Subject)}");
            }
        }

        console.Write(table);
    }

    private static void WriteJson(TextWriter output, StackSnapshot snapshot, IReadOnlyList<ChangeRow> rows) =>
        JsonOutput.Write(output, json =>
        {
            json.WriteStartObject();
            json.WriteString("base", snapshot.Base);
            json.WriteString("upstream", snapshot.Upstream);
            json.WriteString("head", snapshot.Head);
            json.WriteStartArray("changes");
            foreach (var row in rows)
            {
                var record = row.Record;
                json.WriteStartObject();
                if (row.Number == 0)
                {
                    json.WriteNull("number");
                }
                else
                {
                    json.WriteNumber("number", row.Number);
                }

                json.WriteString("slug", row.Slug);
                json.WriteStringOrNull("title", record?.Title);
                json.WriteStringOrNull("kind", record is null ? null : ChangeRecord.Text(record.Kind));
                json.WriteStringOrNull("status", record is null ? null : ChangeRecord.Text(record.Status));
                json.WriteStringOrNull("evidence", record is null ? null : ChangeRecord.Text(record.Evidence));
                json.WriteStringOrNull("group", record?.Group);
                json.WriteStringOrNull("wave", record?.Wave);
                json.WriteStrings("depends_on", record?.DependsOn ?? []);
                json.WriteString("commit", row.Commit.Sha);
                json.WriteStrings("files", row.Commit.Files);
                json.WriteStartArray("fixups");
                foreach (var fixup in row.Fixups)
                {
                    json.WriteStartObject();
                    json.WriteString("commit", fixup.Sha);
                    json.WriteString("subject", fixup.Subject);
                    json.WriteEndObject();
                }

                json.WriteEndArray();
                json.WriteEndObject();
            }

            json.WriteEndArray();
            json.WriteEndObject();
        });
}
