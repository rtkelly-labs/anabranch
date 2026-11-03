using System.Text.Json;

namespace DocsCheck;

/// <summary>The controlled document types and tags, from <c>vocabulary.json</c>.</summary>
internal sealed record Vocabulary(IReadOnlySet<string> Types, IReadOnlySet<string> Tags)
{
    public static Vocabulary Load(string path)
    {
        using var json = JsonDocument.Parse(File.ReadAllText(path));
        var types = json.RootElement.GetProperty("types").EnumerateObject().Select(p => p.Name);
        var tags = json.RootElement.GetProperty("tags").EnumerateArray().Select(t => t.GetString() ?? "");
        return new Vocabulary(types.ToHashSet(StringComparer.Ordinal), tags.ToHashSet(StringComparer.Ordinal));
    }
}
