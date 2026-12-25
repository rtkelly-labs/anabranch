using System.Collections.ObjectModel;
using Oxbow.Core.Stack;

namespace Oxbow.Core.Tests.Stack;

/// <summary>
/// A stack in memory, for the rules' tests. Upstream is the ref <c>upstream</c>; the base is <see cref="BaseSha"/>;
/// commits are added oldest first; files are as they are at the head.
/// </summary>
public sealed class FakeStackSource : IStackSource
{
    public const string BaseSha = "b000000000000000";

    public const string UpstreamSha = "u000000000000000";

    private readonly List<StackCommit> commits = [];

    public Collection<string> Merges { get; } = [];

    public Dictionary<string, string> Files { get; } = new(StringComparer.Ordinal);

    public HashSet<string> UpstreamPaths { get; } = new(StringComparer.Ordinal);

    public string HeadSha => commits.Count > 0 ? commits[^1].Sha : BaseSha;

    public static StackSettings Settings { get; } = new("upstream", "fork");

    /// <summary>Adds a commit that touches the given paths.</summary>
    public FakeStackSource Commit(string subject, params string[] files)
    {
        commits.Add(new StackCommit($"c{commits.Count + 1:D15}", subject, files));
        return this;
    }

    /// <summary>Adds a change: its commit, which adds its record and touches the other files given.</summary>
    public FakeStackSource Change(string slug, string? group = null, string[]? dependsOn = null, string kind = "code", params string[] files)
    {
        var path = $"changes/{slug}.md";
        Files[path] = RecordText(slug, group, dependsOn, kind);
        return Commit($"fork({slug}): {slug.Replace('_', ' ')}", [path, .. files]);
    }

    public static string RecordText(string slug, string? group = null, string[]? dependsOn = null, string kind = "code") =>
        $"---\nslug: {slug}\ntitle: \"{slug}\"\nstatus: fork-only\nkind: {kind}\n"
        + (group is null ? "" : $"group: {group}\n")
        + (dependsOn is null ? "" : $"depends_on: [{string.Join(", ", dependsOn)}]\n")
        + "---\n";

    public StackSnapshot Load() => StackSnapshot.Load(this, Settings);

    public string Resolve(string revision) => revision switch
    {
        "HEAD" => HeadSha,
        "upstream" => UpstreamSha,
        _ when revision == BaseSha || commits.Any(c => c.Sha == revision) => revision,
        _ => throw new OxbowException($"'{revision}' does not name a commit"),
    };

    public string MergeBase(string a, string b) => BaseSha;

    public IReadOnlyList<StackCommit> CommitsBetween(string stackBase, string head)
    {
        Assert.AreEqual(BaseSha, stackBase);
        Assert.AreEqual(HeadSha, head);
        return commits;
    }

    public IReadOnlyList<string> MergesBetween(string stackBase, string head) => Merges;

    public IReadOnlyDictionary<string, string> FilesUnder(string revision, string directory)
    {
        Assert.AreEqual(HeadSha, revision);
        return Files.Where(file => file.Key.StartsWith(directory + "/", StringComparison.Ordinal))
            .ToDictionary(file => file.Key, file => file.Value, StringComparer.Ordinal);
    }

    public IReadOnlySet<string> Paths(string revision) =>
        revision == BaseSha ? UpstreamPaths : throw new AssertFailedException($"only the base's paths are read, not {revision}'s");
}
