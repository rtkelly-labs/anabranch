namespace Oxbow.Core.Merging;

/// <summary>A JSON array written one object per line, and the layout needed to write it back byte for byte.</summary>
internal sealed record KeyedFile(IReadOnlyList<KeyedEntry> Entries, string Indent, string Newline, bool FinalNewline)
{
    public IReadOnlyList<string> Keys => [.. Entries.Select(entry => entry.Key)];

    public IEnumerable<string> RepeatedKeys => Entries.GroupBy(entry => entry.Key).Where(group => group.Count() > 1).Select(group => group.Key);

    public Dictionary<string, KeyedEntry> ByKey() => Entries.ToDictionary(entry => entry.Key);

    /// <summary>Reads a file; null when writing it back would not give the same text.</summary>
    public static KeyedFile? Parse(string text, IReadOnlySet<string> valueFields)
    {
        var newline = text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        return text.Split(newline) switch
        {
            ["[", .. var body, "]", ""] => Read(body, finalNewline: true),
            ["[", .. var body, "]"] => Read(body, finalNewline: false),
            _ => null,
        };

        // Lenient line by line: a missing comma, an odd indent or a line that is no entry all fail the comparison.
        KeyedFile? Read(string[] body, bool finalNewline)
        {
            var indent = body is [var first, ..] ? first[..^first.TrimStart().Length] : "  ";
            var entries = body.Select(line => KeyedEntry.Parse(Unwrap(line, indent), valueFields)).OfType<KeyedEntry>().ToList();
            var file = new KeyedFile(entries, indent, newline, finalNewline);
            return file.Render(entries) == text ? file : null;
        }
    }

    /// <summary>These entries, in this file's layout.</summary>
    public string Render(IReadOnlyList<KeyedEntry> entries) =>
        string.Join(Newline, [
            "[",
            .. entries.Select((entry, i) => Indent + entry.Text + (i < entries.Count - 1 ? "," : "")),
            "]",
            .. FinalNewline ? [""] : Array.Empty<string>(),
        ]);

    private static string Unwrap(string line, string indent)
    {
        var json = line.StartsWith(indent, StringComparison.Ordinal) ? line[indent.Length..] : line;
        return json.EndsWith(',') ? json[..^1] : json;
    }
}
