namespace Oxbow.Core.Records;

/// <summary>Whether a change edits upstream's files.</summary>
public enum ChangeKind
{
    /// <summary>Changes upstream's code.</summary>
    Code,

    /// <summary>Adds only the fork's own files: packaging, CI, documents.</summary>
    Addition,
}

/// <summary>Where a change stands with upstream (decision 15).</summary>
public enum ChangeStatus
{
    ForkOnly,
    Candidate,
    Offered,
    Accepted,
    Released,
    Declined,
}

/// <summary>What shows a code change is needed.</summary>
public enum ChangeEvidence
{
    /// <summary>Its tests fail, or do not compile, without its code.</summary>
    FailingTest,

    /// <summary>A measured improvement: its tests guard behaviour and pass either way.</summary>
    Benchmark,
}

/// <summary>Something wrong with one record, by its path.</summary>
public sealed record RecordProblem(string Path, string Message)
{
    public override string ToString() => $"{Path}: {Message}";
}

/// <summary>A record parsed: the record when it is valid, and every problem found either way.</summary>
public sealed record RecordResult(ChangeRecord? Record, IReadOnlyList<RecordProblem> Problems);

/// <summary>
/// One change's record, <c>changes/&lt;slug&gt;.md</c>: frontmatter that describes the change, then a body for
/// people. The body is not read.
/// </summary>
public sealed record ChangeRecord(
    string Slug,
    string Path,
    string Title,
    ChangeKind Kind,
    ChangeStatus Status,
    IReadOnlyList<string> DependsOn,
    ChangeEvidence Evidence = ChangeEvidence.FailingTest,
    string? Group = null,
    string? Upstream = null,
    string? Wave = null)
{
    public static IReadOnlyList<string> Fields { get; } =
        ["slug", "title", "status", "kind", "evidence", "depends_on", "group", "upstream", "wave"];

    private static readonly Dictionary<string, ChangeStatus> Statuses = new(StringComparer.Ordinal)
    {
        ["fork-only"] = ChangeStatus.ForkOnly,
        ["candidate"] = ChangeStatus.Candidate,
        ["offered"] = ChangeStatus.Offered,
        ["accepted"] = ChangeStatus.Accepted,
        ["released"] = ChangeStatus.Released,
        ["declined"] = ChangeStatus.Declined,
    };

    private static readonly Dictionary<string, ChangeKind> Kinds = new(StringComparer.Ordinal)
    {
        ["code"] = ChangeKind.Code,
        ["addition"] = ChangeKind.Addition,
    };

    private static readonly Dictionary<string, ChangeEvidence> Evidences = new(StringComparer.Ordinal)
    {
        ["failing-test"] = ChangeEvidence.FailingTest,
        ["benchmark"] = ChangeEvidence.Benchmark,
    };

    /// <summary>The status as a record writes it, such as <c>fork-only</c>.</summary>
    public static string Text(ChangeStatus status) => Statuses.First(entry => entry.Value == status).Key;

    /// <summary>The kind as a record writes it.</summary>
    public static string Text(ChangeKind kind) => Kinds.First(entry => entry.Value == kind).Key;

    /// <summary>The evidence as a record writes it.</summary>
    public static string Text(ChangeEvidence evidence) => Evidences.First(entry => entry.Value == evidence).Key;

    /// <summary>Reads a record. Never throws for what the text says: every problem is returned.</summary>
    public static RecordResult Parse(string path, string text) => Parse(path, text, FlatFrontmatterReader.Instance);

    internal static RecordResult Parse(string path, string text, IFrontmatterReader reader)
    {
        ArgumentNullException.ThrowIfNull(reader);
        var frontmatter = reader.Read(text);
        var problems = new List<string>(frontmatter.Problems);
        var fields = frontmatter.Fields;

        foreach (var key in fields.Keys.Where(key => !Fields.Contains(key)))
        {
            problems.Add($"unknown field '{key}' (known: {string.Join(", ", Fields)})");
        }

        var slug = Required(fields, "slug", problems);
        if (slug is not null && !Records.Slug.IsValid(slug))
        {
            problems.Add($"slug '{slug}' is not three lower-case words joined by underscores");
        }

        var title = Required(fields, "title", problems);
        var status = OneOf(fields, "status", Statuses, required: true, problems);
        var kind = OneOf(fields, "kind", Kinds, required: true, problems);
        var evidence = OneOf(fields, "evidence", Evidences, required: false, problems) ?? ChangeEvidence.FailingTest;
        var dependsOn = ReadDependsOn(fields, slug, problems);
        var group = Optional(fields, "group", problems);
        var upstream = Optional(fields, "upstream", problems);
        var wave = Optional(fields, "wave", problems);

        if (problems.Count > 0)
        {
            return new RecordResult(null, [.. problems.Select(message => new RecordProblem(path, message))]);
        }

        var record = new ChangeRecord(
            slug!,
            path,
            title!,
            kind!.Value,
            status!.Value,
            dependsOn,
            evidence,
            group,
            upstream,
            wave);
        return new RecordResult(record, []);
    }

    private static string? Required(IReadOnlyDictionary<string, FrontmatterValue> fields, string key, List<string> problems)
    {
        if (!fields.TryGetValue(key, out var value))
        {
            problems.Add($"no {key}");
            return null;
        }

        if (value.Text is not { Length: > 0 } text)
        {
            problems.Add($"{key} is empty or a list");
            return null;
        }

        return text;
    }

    private static string? Optional(IReadOnlyDictionary<string, FrontmatterValue> fields, string key, List<string> problems)
    {
        if (!fields.TryGetValue(key, out var value))
        {
            return null;
        }

        if (value.Items is not null)
        {
            problems.Add($"{key} is a list, not one value");
        }

        return value.Text is { Length: > 0 } text ? text : null;
    }

    private static T? OneOf<T>(
        IReadOnlyDictionary<string, FrontmatterValue> fields,
        string key,
        Dictionary<string, T> values,
        bool required,
        List<string> problems)
        where T : struct, Enum
    {
        if (!fields.TryGetValue(key, out var value))
        {
            if (required)
            {
                problems.Add($"no {key}");
            }

            return null;
        }

        if (value.Text is { } text && values.TryGetValue(text, out var known))
        {
            return known;
        }

        problems.Add($"{key} is '{value.Text ?? "[list]"}', not {string.Join(", ", values.Keys)}");
        return null;
    }

    private static string[] ReadDependsOn(IReadOnlyDictionary<string, FrontmatterValue> fields, string? slug, List<string> problems)
    {
        if (!fields.TryGetValue("depends_on", out var value))
        {
            return [];
        }

        if (value.Items is not { } items)
        {
            problems.Add("depends_on is not a [slug, ...] list");
            return [];
        }

        foreach (var item in items.Where(item => !Records.Slug.IsValid(item)))
        {
            problems.Add($"depends_on names '{item}', which is not a slug");
        }

        if (slug is not null && items.Contains(slug, StringComparer.Ordinal))
        {
            problems.Add("depends_on names the change itself");
        }

        return [.. items];
    }
}
