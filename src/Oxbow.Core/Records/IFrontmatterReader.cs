namespace Oxbow.Core.Records;

/// <summary>
/// Reads the frontmatter at the top of a record into fields. The seam where a YAML library can replace
/// <see cref="FlatFrontmatterReader"/>; only <see cref="ChangeRecord"/> uses it.
/// </summary>
public interface IFrontmatterReader
{
    Frontmatter Read(string text);
}

/// <summary>A field's value: text, or a list of items.</summary>
public sealed record FrontmatterValue(string? Text, IReadOnlyList<string>? Items)
{
    public static FrontmatterValue Of(string text) => new(text, null);

    public static FrontmatterValue ListOf(IReadOnlyList<string> items) => new(null, items);
}

/// <summary>The fields read, in the order they appear, and anything that could not be read.</summary>
public sealed record Frontmatter(IReadOnlyDictionary<string, FrontmatterValue> Fields, IReadOnlyList<string> Problems);
