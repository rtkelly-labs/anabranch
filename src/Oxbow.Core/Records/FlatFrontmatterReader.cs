namespace Oxbow.Core.Records;

/// <summary>
/// The flat subset of YAML that records use, ported from Lake.Stack: <c>key: value</c>, a <c>"quoted string"</c>,
/// or a <c>[a, b]</c> list, each with an optional trailing <c> # comment</c>. Nothing nests.
/// </summary>
public sealed class FlatFrontmatterReader : IFrontmatterReader
{
    public static FlatFrontmatterReader Instance { get; } = new();

    public Frontmatter Read(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var fields = new Dictionary<string, FrontmatterValue>(StringComparer.Ordinal);
        var problems = new List<string>();
        var lines = text.ReplaceLineEndings("\n").Split('\n');
        if (lines[0] != "---")
        {
            problems.Add("no frontmatter: the file must start with a '---' line");
            return new Frontmatter(fields, problems);
        }

        var end = Array.IndexOf(lines, "---", 1);
        if (end < 0)
        {
            problems.Add("the frontmatter has no closing '---' line");
            return new Frontmatter(fields, problems);
        }

        for (var i = 1; i < end; i++)
        {
            var line = lines[i];
            if (line.Trim().Length == 0 || line.TrimStart().StartsWith('#'))
            {
                continue;
            }

            var colon = line.IndexOf(':', StringComparison.Ordinal);
            if (colon <= 0)
            {
                problems.Add($"frontmatter line {i + 1} is not 'key: value'");
                continue;
            }

            var key = line[..colon].Trim();
            if (Value(key, line[(colon + 1)..].Trim(), problems) is not { } value)
            {
                continue;
            }

            if (!fields.TryAdd(key, value))
            {
                problems.Add($"'{key}' appears twice");
            }
        }

        return new Frontmatter(fields, problems);
    }

    /// <summary>A value as a field's text, quoted only when it must be; null when this reader could not read it back.</summary>
    public static string? Write(string value) =>
        new[] { value, $"\"{value}\"" }.FirstOrDefault(written =>
            Instance.Read($"---\nfield: {written}\n---\n") is { Problems.Count: 0 } read && read.Fields["field"].Text == value);

    private static FrontmatterValue? Value(string key, string value, List<string> problems)
    {
        if (value.StartsWith('"'))
        {
            var close = value.IndexOf('"', 1);
            if (close < 0)
            {
                problems.Add($"'{key}' has an unterminated quoted string");
                return null;
            }

            var quoted = value[1..close];
            var after = value[(close + 1)..].Trim();
            if (quoted.Contains('\\', StringComparison.Ordinal) || (after.Length > 0 && !after.StartsWith('#')))
            {
                problems.Add($"'{key}' has a quoted string with an escape or text after it, which this reader does not take");
                return null;
            }

            return FrontmatterValue.Of(quoted);
        }

        if (value.StartsWith('\'') || value.StartsWith('|') || value.StartsWith('>'))
        {
            problems.Add($"'{key}' is a single-quoted or block value, which this reader does not take: use \"double quotes\" on one line");
            return null;
        }

        var comment = value.StartsWith('#') ? 0 : value.IndexOf(" #", StringComparison.Ordinal);
        if (comment >= 0)
        {
            value = value[..comment].TrimEnd();
        }

        if (!value.StartsWith('['))
        {
            return FrontmatterValue.Of(value);
        }

        if (!value.EndsWith(']'))
        {
            problems.Add($"'{key}' starts a [a, b] list but does not close it on the same line");
            return null;
        }

        return FrontmatterValue.ListOf(
            value[1..^1].Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries));
    }
}
