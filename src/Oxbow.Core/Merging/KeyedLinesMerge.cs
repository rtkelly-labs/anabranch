using System.Text;
using System.Text.Json;

namespace Oxbow.Core.Merging;

/// <summary>The outcome of a keyed merge: the merged text, the entries that conflict, or a file it cannot merge.</summary>
public sealed record KeyedMergeResult(string? Merged, IReadOnlyList<string> Conflicts, string? NotKeyed)
{
    public bool Clean => Merged != null;

    internal static KeyedMergeResult Of(string merged) => new(merged, [], null);

    internal static KeyedMergeResult Conflicting(IReadOnlyList<string> conflicts) => new(null, conflicts, null);

    internal static KeyedMergeResult Declined(string reason) => new(null, [], reason);
}

/// <summary>
/// A three-way merge of a JSON array written one object per line, such as a generated manifest. Each entry is
/// identified by its fields other than the value fields (a hash, say), so an update is applied to the entry it
/// names wherever that entry now sits, instead of to the lines around it. A side that changed one entry's value
/// and a side that added entries beside it therefore merge cleanly, where a line merge would conflict.
/// </summary>
/// <remarks>
/// It only merges what it can write back byte for byte: a file that is not exactly <c>[</c>, one object per line
/// with a comma after all but the last, and <c>]</c>, is declined, and the caller falls back to a text merge.
/// Unchanged entries keep their text; a changed entry has only the changed values replaced.
/// </remarks>
public static class KeyedLinesMerge
{
    public static KeyedMergeResult Merge(string ancestor, string ours, string theirs, IReadOnlySet<string> valueFields)
    {
        if (Parse(ours, valueFields) is not { } mine)
        {
            return KeyedMergeResult.Declined("ours is not one JSON object per line in an array");
        }

        if (Parse(ancestor, valueFields) is not { } @base || Parse(theirs, valueFields) is not { } other)
        {
            return KeyedMergeResult.Declined("the ancestor or theirs is not one JSON object per line in an array");
        }

        var twice = new[] { @base, mine, other }
            .SelectMany(file => file.Entries.GroupBy(e => e.Key).Where(g => g.Count() > 1).Select(g => g.Key))
            .Distinct()
            .ToList();
        if (twice.Count > 0)
        {
            return KeyedMergeResult.Conflicting(twice.Select(key => $"{key}: named more than once").ToList());
        }

        var baseByKey = @base.Entries.ToDictionary(e => e.Key);
        var theirsByKey = other.Entries.ToDictionary(e => e.Key);
        var conflicts = new List<string>();

        // Ours, with each entry updated, kept or removed by what theirs did to it.
        var result = mine.Entries
            .Select(entry => Resolve(entry, baseByKey.GetValueOrDefault(entry.Key), theirsByKey.GetValueOrDefault(entry.Key), conflicts))
            .OfType<Entry>()
            .ToList();

        // Ours removed an entry theirs changed: both meant something different by it.
        var oursKeys = mine.Entries.Select(e => e.Key).ToHashSet();
        conflicts.AddRange(@base.Entries
            .Where(e => !oursKeys.Contains(e.Key) && theirsByKey.TryGetValue(e.Key, out var t) && t.Text != e.Text)
            .Select(e => $"{e.Key}: removed in ours, changed in theirs"));

        // Theirs added entries: each goes beside its neighbour in theirs.
        for (var i = 0; i < other.Entries.Count; i++)
        {
            var added = other.Entries[i];
            if (baseByKey.ContainsKey(added.Key) || oursKeys.Contains(added.Key))
            {
                continue;
            }

            result.Insert(InsertionPoint(result, other.Entries, i), added);
        }

        return conflicts.Count > 0
            ? KeyedMergeResult.Conflicting(conflicts)
            : KeyedMergeResult.Of(mine.Render(result));
    }

    // One of ours, given the ancestor's and theirs (either may be missing). Null removes it.
    private static Entry? Resolve(Entry ours, Entry? ancestor, Entry? theirs, List<string> conflicts)
    {
        if (ancestor == null)
        {
            // Added by ours, or by both.
            if (theirs != null && theirs.Text != ours.Text)
            {
                conflicts.Add($"{ours.Key}: added differently on each side");
            }

            return ours;
        }

        if (theirs == null)
        {
            if (ours.Text == ancestor.Text)
            {
                return null;
            }

            conflicts.Add($"{ours.Key}: changed in ours, removed in theirs");
            return ours;
        }

        if (ours.Text == ancestor.Text)
        {
            return theirs;
        }

        if (theirs.Text == ancestor.Text || theirs.Text == ours.Text)
        {
            return ours;
        }

        return MergeValues(ours, ancestor, theirs, conflicts);
    }

    // Both sides changed the entry's values: take each value from the side that changed it.
    private static Entry MergeValues(Entry ours, Entry ancestor, Entry theirs, List<string> conflicts)
    {
        var names = ours.Values.Keys.Union(ancestor.Values.Keys).Union(theirs.Values.Keys).ToList();
        if (names.Any(n => !ours.Values.ContainsKey(n) || !theirs.Values.ContainsKey(n) || !ancestor.Values.ContainsKey(n)))
        {
            conflicts.Add($"{ours.Key}: a value was added or removed on one side and changed on the other");
            return ours;
        }

        var replacements = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var name in names)
        {
            var (a, o, t) = (ancestor.Values[name].Raw, ours.Values[name].Raw, theirs.Values[name].Raw);
            if (o == a && t != a)
            {
                replacements[name] = t;
            }
            else if (o != a && t != a && o != t)
            {
                conflicts.Add($"{ours.Key}: \"{name}\" changed differently on each side");
            }
        }

        return ours.WithValues(replacements);
    }

    // After the nearest entry before it in theirs that the result has; else before the nearest after it; else last.
    private static int InsertionPoint(List<Entry> result, IReadOnlyList<Entry> theirs, int index)
    {
        var positions = result.Select((e, i) => (e.Key, i)).ToDictionary(p => p.Key, p => p.i);
        for (var before = index - 1; before >= 0; before--)
        {
            if (positions.TryGetValue(theirs[before].Key, out var at))
            {
                return at + 1;
            }
        }

        for (var after = index + 1; after < theirs.Count; after++)
        {
            if (positions.TryGetValue(theirs[after].Key, out var at))
            {
                return at;
            }
        }

        return result.Count;
    }

    private static KeyedFile? Parse(string text, IReadOnlySet<string> valueFields)
    {
        var newline = text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        var finalNewline = text.EndsWith(newline, StringComparison.Ordinal);
        var lines = (finalNewline ? text[..^newline.Length] : text).Split(newline);
        if (lines.Length < 2 || lines[0] != "[" || lines[^1] != "]")
        {
            return null;
        }

        var body = lines[1..^1];
        var indent = body.Length > 0 ? body[0][..(body[0].Length - body[0].TrimStart().Length)] : "  ";
        var entries = new List<Entry>();
        for (var i = 0; i < body.Length; i++)
        {
            var line = body[i];
            var last = i == body.Length - 1;
            if (!line.StartsWith(indent, StringComparison.Ordinal) || line.EndsWith(',') == last)
            {
                return null;
            }

            var json = last ? line[indent.Length..] : line[indent.Length..^1];
            if (Entry.Parse(json, valueFields) is not { } entry)
            {
                return null;
            }

            entries.Add(entry);
        }

        var file = new KeyedFile(entries, indent, newline, finalNewline);

        // Merge only what can be written back exactly as it was read.
        return file.Render(entries) == text ? file : null;
    }

    private sealed record KeyedFile(IReadOnlyList<Entry> Entries, string Indent, string Newline, bool FinalNewline)
    {
        public string Render(IReadOnlyList<Entry> entries)
        {
            var text = new StringBuilder("[").Append(Newline);
            for (var i = 0; i < entries.Count; i++)
            {
                text.Append(Indent).Append(entries[i].Text).Append(i < entries.Count - 1 ? "," : "").Append(Newline);
            }

            text.Append(']');
            return FinalNewline ? text.Append(Newline).ToString() : text.ToString();
        }
    }

    /// <summary>A value's raw JSON text and where it sits in the entry's line.</summary>
    private sealed record Value(string Raw, int Start);

    private sealed record Entry(string Key, string Text, IReadOnlyDictionary<string, Value> Values)
    {
        public static Entry? Parse(string text, IReadOnlySet<string> valueFields)
        {
            var bytes = Encoding.UTF8.GetBytes(text);
            var reader = new Utf8JsonReader(bytes);
            var identity = new SortedDictionary<string, string>(StringComparer.Ordinal);
            var values = new Dictionary<string, Value>(StringComparer.Ordinal);
            try
            {
                if (!reader.Read() || reader.TokenType != JsonTokenType.StartObject)
                {
                    return null;
                }

                while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
                {
                    var name = reader.GetString()!;
                    reader.Read();
                    var start = (int)reader.TokenStartIndex;
                    reader.Skip();
                    var raw = Encoding.UTF8.GetString(bytes, start, (int)reader.BytesConsumed - start);
                    if (identity.ContainsKey(name) || values.ContainsKey(name))
                    {
                        return null;
                    }

                    if (valueFields.Contains(name))
                    {
                        values[name] = new Value(raw, Encoding.UTF8.GetCharCount(bytes, 0, start));
                    }
                    else
                    {
                        identity[name] = raw;
                    }
                }

                if (reader.TokenType != JsonTokenType.EndObject || reader.Read())
                {
                    return null;
                }
            }
            catch (JsonException)
            {
                return null;
            }

            var key = "{" + string.Join(", ", identity.Select(p => $"\"{p.Key}\": {p.Value}")) + "}";
            return new Entry(key, text, values);
        }

        /// <summary>This entry's line with some values replaced, the rest of the text untouched.</summary>
        public Entry WithValues(IReadOnlyDictionary<string, string> replacements)
        {
            // From the end of the line back, so the earlier values' positions still hold.
            var text = new StringBuilder(Text);
            foreach (var (name, raw) in replacements.OrderByDescending(r => Values[r.Key].Start))
            {
                var old = Values[name];
                text.Remove(old.Start, old.Raw.Length).Insert(old.Start, raw);
            }

            // The result is written out, never merged again, so the values' positions need not be updated.
            return this with { Text = text.ToString() };
        }
    }
}
