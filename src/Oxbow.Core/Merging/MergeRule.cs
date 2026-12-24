namespace Oxbow.Core.Merging;

/// <summary>
/// How one file is merged when a rewrite replays a change onto a tree that moved under it: a path and its
/// strategy. Written <c>&lt;path&gt;=keyed-lines:values=&lt;field&gt;[,&lt;field&gt;...]</c>, for example
/// <c>eng/lake/strip-members.json=keyed-lines:values=sha256</c>: a JSON array of one object per line, each
/// identified by its fields other than <c>sha256</c>.
/// </summary>
public sealed record MergeRule(string Path, IReadOnlySet<string> ValueFields)
{
    public const string KeyedLines = "keyed-lines";

    /// <summary>The strategy's own part, as the merge driver is given it: <c>keyed-lines:values=sha256</c>.</summary>
    public string Strategy => $"{KeyedLines}:values={string.Join(',', ValueFields.Order(StringComparer.Ordinal))}";

    public override string ToString() => $"{Path}={Strategy}";

    public static MergeRule Parse(string text)
    {
        var equals = text.IndexOf('=', StringComparison.Ordinal);
        if (equals <= 0)
        {
            throw new FormatException($"'{text}': expected <path>={KeyedLines}:values=<field>,...");
        }

        var path = text[..equals];
        if (path.Any(char.IsWhiteSpace) || path.StartsWith('/') || path.Contains('\\', StringComparison.Ordinal))
        {
            throw new FormatException($"'{path}': a path relative to the repository root, with forward slashes and no spaces");
        }

        return new MergeRule(path, ParseStrategy(text[(equals + 1)..]));
    }

    /// <summary>Reads the strategy part, <c>keyed-lines:values=a,b</c>, into its value fields.</summary>
    public static IReadOnlySet<string> ParseStrategy(string strategy)
    {
        const string Values = ":values=";
        if (!strategy.StartsWith(KeyedLines + Values, StringComparison.Ordinal))
        {
            throw new FormatException($"'{strategy}': the only strategy is {KeyedLines}{Values}<field>,...");
        }

        var fields = strategy[(KeyedLines.Length + Values.Length)..]
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return fields.Length > 0
            ? fields.ToHashSet(StringComparer.Ordinal)
            : throw new FormatException($"'{strategy}': name at least one value field");
    }
}
