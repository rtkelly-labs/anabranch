using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace Oxbow.Core.Merging;

/// <summary>One line's object: its identity (the fields that are not values), its text, and its values by name.</summary>
internal sealed record KeyedEntry(string Key, string Text, IReadOnlyDictionary<string, JsonField> Values)
{
    /// <summary>Reads an entry; null when the text is not one JSON object, or names a field twice.</summary>
    public static KeyedEntry? Parse(string text, IReadOnlySet<string> valueFields)
    {
        if (JsonField.ReadObject(text) is not { } fields || fields.DistinctBy(field => field.Name).Count() < fields.Count)
        {
            return null;
        }

        var identity = fields
            .Where(field => !valueFields.Contains(field.Name))
            .OrderBy(field => field.Name, StringComparer.Ordinal)
            .Select(field => $"\"{JsonEncodedText.Encode(field.Name, JavaScriptEncoder.UnsafeRelaxedJsonEscaping)}\": {field.Raw}");
        var values = fields.Where(field => valueFields.Contains(field.Name)).ToDictionary(field => field.Name);
        return new KeyedEntry($"{{{string.Join(", ", identity)}}}", text, values);
    }

    public bool HasSameValueNames(KeyedEntry other) => Values.Keys.ToHashSet().SetEquals(other.Values.Keys);

    /// <summary>This entry with the named values taken from another, the rest of the text untouched.</summary>
    /// <remarks>For writing out, not for merging again: <see cref="Values"/> still describes the text before.</remarks>
    public KeyedEntry WithValuesOf(KeyedEntry other, IEnumerable<string> names) => this with
    {
        // From the end of the line back, so the earlier values' positions still hold.
        Text = names.Select(name => Values[name])
            .OrderByDescending(value => value.Start)
            .Aggregate(Text, (text, value) => text[..value.Start] + other.Values[value.Name].Raw + text[value.End..]),
    };
}

/// <summary>A field of a JSON object: its name, its value's raw JSON, and where that sits in the object's text.</summary>
internal sealed record JsonField(string Name, string Raw, int Start)
{
    public int End => Start + Raw.Length;

    /// <summary>The fields of the one JSON object a text holds, in order; null when it holds anything else.</summary>
    public static IReadOnlyList<JsonField>? ReadObject(string text)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        var reader = new Utf8JsonReader(bytes);
        var fields = new List<JsonField>();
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
                fields.Add(new JsonField(name, raw, Encoding.UTF8.GetCharCount(bytes, 0, start)));
            }

            return reader.TokenType == JsonTokenType.EndObject && !reader.Read() ? fields : null;
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException)
        {
            // InvalidOperationException is a name that is not text, such as "\uDEAD" alone.
            return null;
        }
    }
}
