using Oxbow.Core.Records;

namespace Oxbow.Core.Adoption;

/// <summary>A field removed from a record because Oxbow does not know it, with its value as written.</summary>
public sealed record DroppedField(string Slug, string Field, string Value);

/// <summary>A numbered record converted: its new text, and the fields it lost.</summary>
public sealed record ConvertedRecord(string Text, IReadOnlyList<DroppedField> Dropped);

/// <summary>
/// Converts a numbered record (Lake.Stack's <c>docs/changes/NNNN-*.md</c>) to a slugged one. The frontmatter is
/// rewritten line by line, so every line kept is kept exactly; the body is left alone.
/// </summary>
public static class RecordConversion
{
    private static readonly Dictionary<string, string> Statuses = new(StringComparer.Ordinal)
    {
        ["fork-only"] = "fork-only",
        ["proposed-upstream"] = "offered",
        ["upstreamed"] = "released",
    };

    /// <summary>
    /// Adds <c>slug</c> (and <c>group</c>), maps <c>depends_on</c> numbers to slugs and <c>status</c> to decision
    /// 15's, and removes any field a record does not have. Throws <see cref="OxbowException"/>, naming the record,
    /// for a status or dependency it cannot map.
    /// </summary>
    public static ConvertedRecord Convert(string path, string text, AdoptionEntry entry, AdoptionMap map)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(map);
        var frontmatter = FlatFrontmatterReader.Instance.Read(text);
        if (frontmatter.Problems.Count > 0)
        {
            throw new OxbowException($"{path}: {frontmatter.Problems[0]}");
        }

        // Only the frontmatter is rewritten, with the record's own line ending; from its closing line on, the
        // text is kept as it is.
        var first = text.IndexOf('\n', StringComparison.Ordinal);
        var newline = first > 0 && text[first - 1] == '\r' ? "\r\n" : "\n";
        var lines = text.ReplaceLineEndings("\n").Split('\n');
        var end = Array.IndexOf(lines, "---", 1);
        var rest = 0;
        for (var i = 0; i < end; i++)
        {
            rest = text.IndexOf('\n', rest) + 1;
        }

        var output = new List<string> { lines[0], $"slug: {entry.Slug}" };
        var dropped = new List<DroppedField>();
        for (var i = 1; i < end; i++)
        {
            var line = lines[i];
            var colon = line.IndexOf(':', StringComparison.Ordinal);
            if (line.Trim().Length == 0 || line.TrimStart().StartsWith('#') || colon <= 0)
            {
                output.Add(line);
                continue;
            }

            var key = line[..colon].Trim();
            var value = frontmatter.Fields[key];
            switch (key)
            {
                case "slug" or "group":
                    // The map decides these.
                    break;
                case "status":
                    output.Add($"status: {Status(path, value.Text ?? "")}");
                    break;
                case "depends_on":
                    output.Add($"depends_on: [{string.Join(", ", Dependencies(path, value).Select(item => Dependency(path, item, map)))}]");
                    break;
                case var known when ChangeRecord.Fields.Contains(known):
                    output.Add(line);
                    break;
                default:
                    dropped.Add(new DroppedField(entry.Slug, key, line[(colon + 1)..].Trim()));
                    break;
            }
        }

        if (entry.Group is { } group)
        {
            output.Add($"group: {group}");
        }

        return new ConvertedRecord(string.Join(newline, output) + newline + text[rest..], dropped);
    }

    private static string Status(string path, string status) =>
        Statuses.TryGetValue(status, out var mapped)
            ? mapped
            : throw new OxbowException($"{path}: status '{status}' has no equivalent; change it before adopting");

    private static IReadOnlyList<string> Dependencies(string path, FrontmatterValue value) =>
        value.Items ?? (value.Text is { Length: > 0 } text
            ? throw new OxbowException($"{path}: depends_on is '{text}', not a list; write it as [{text}] before adopting")
            : []);

    private static string Dependency(string path, string item, AdoptionMap map)
    {
        var text = item.Trim('"', '\'');
        if (map.Find(AdoptionMap.Number(text) ?? -1) is { } entry)
        {
            return entry.Slug;
        }

        throw new OxbowException($"{path}: depends_on names {text}, which is not in the map");
    }
}
