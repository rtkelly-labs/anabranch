using Oxbow.Core.Records;

namespace Oxbow.Core.Stack;

/// <summary>
/// The stack as it is at one head: where it leaves upstream, its commits oldest first, and the records in its
/// tree. Everything after <see cref="Load"/> is pure.
/// </summary>
public sealed class StackSnapshot
{
    public required StackSettings Settings { get; init; }

    public required string Head { get; init; }

    public required string Upstream { get; init; }

    /// <summary>The merge base of the head and upstream, where the stack starts.</summary>
    public required string Base { get; init; }

    /// <summary>Every commit above the base, oldest first, except merges.</summary>
    public required IReadOnlyList<StackCommit> Commits { get; init; }

    public required IReadOnlyList<string> Merges { get; init; }

    /// <summary>The valid records at the head, by slug.</summary>
    public required IReadOnlyDictionary<string, ChangeRecord> Records { get; init; }

    public required IReadOnlyList<RecordProblem> RecordProblems { get; init; }

    /// <summary>Upstream's files at the base, read only when a rule needs them.</summary>
    public required Lazy<IReadOnlySet<string>> UpstreamPaths { get; init; }

    /// <summary>What a commit's subject says it is, under this stack's prefix.</summary>
    public Subject SubjectOf(StackCommit commit)
    {
        ArgumentNullException.ThrowIfNull(commit);
        return Subject.Parse(Settings.Prefix, commit.Subject);
    }

    public static StackSnapshot Load(IStackSource source, StackSettings settings)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(settings);
        var head = source.Resolve(settings.Head);
        var upstream = source.Resolve(settings.Upstream);
        var stackBase = source.MergeBase(head, upstream);

        var records = new Dictionary<string, ChangeRecord>(StringComparer.Ordinal);
        var problems = new List<RecordProblem>();
        foreach (var (path, text) in source.FilesUnder(head, settings.ChangesDirectory).OrderBy(file => file.Key, StringComparer.Ordinal))
        {
            if (!IsRecordPath(settings.ChangesDirectory, path))
            {
                continue;
            }

            var result = ChangeRecord.Parse(path, text);
            problems.AddRange(result.Problems);
            if (result.Record is { } record && !records.TryAdd(record.Slug, record))
            {
                problems.Add(new RecordProblem(path, $"{records[record.Slug].Path} has the same slug"));
            }
        }

        return new StackSnapshot
        {
            Settings = settings,
            Head = head,
            Upstream = upstream,
            Base = stackBase,
            Commits = source.CommitsBetween(stackBase, head),
            Merges = source.MergesBetween(stackBase, head),
            Records = records,
            RecordProblems = problems,
            UpstreamPaths = new(() => source.Paths(stackBase)),
        };
    }

    /// <summary>A Markdown file directly in the records' directory, other than its README.</summary>
    public static bool IsRecordPath(string directory, string path)
    {
        ArgumentNullException.ThrowIfNull(directory);
        ArgumentNullException.ThrowIfNull(path);
        var prefix = directory.TrimEnd('/') + "/";
        if (!path.StartsWith(prefix, StringComparison.Ordinal))
        {
            return false;
        }

        var name = path[prefix.Length..];
        return !name.Contains('/', StringComparison.Ordinal)
            && name.EndsWith(".md", StringComparison.Ordinal)
            && !string.Equals(name, "README.md", StringComparison.OrdinalIgnoreCase);
    }
}
