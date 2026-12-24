using System.Collections.Immutable;

namespace Oxbow.Core.Stack;

/// <summary>A file tree held in memory: each path's content. A path that is not in the tree is an absent file.</summary>
public sealed class Tree : IEquatable<Tree>
{
    public static readonly Tree Empty = new(ImmutableSortedDictionary.Create<string, string>(StringComparer.Ordinal));

    Tree(ImmutableSortedDictionary<string, string> files) => Files = files;

    public ImmutableSortedDictionary<string, string> Files { get; }

    public static Tree Of(IEnumerable<KeyValuePair<string, string>> files) =>
        new(ImmutableSortedDictionary.CreateRange(StringComparer.Ordinal, files));

    /// <summary>The content at a path, or null when the file is absent.</summary>
    public string? this[string path] => Files.TryGetValue(path, out var content) ? content : null;

    /// <summary>The tree with one path set, or removed when <paramref name="content"/> is null.</summary>
    public Tree With(string path, string? content) =>
        new(content is null ? Files.Remove(path) : Files.SetItem(path, content));

    public bool Equals(Tree? other) =>
        other is not null && Files.Count == other.Files.Count && Files.SequenceEqual(other.Files);

    public override bool Equals(object? obj) => Equals(obj as Tree);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        foreach (var (path, content) in Files)
        {
            hash.Add(path, StringComparer.Ordinal);
            hash.Add(content, StringComparer.Ordinal);
        }
        return hash.ToHashCode();
    }

    public override string ToString() => "{" + string.Join(", ", Files.Select(f => $"{f.Key}={f.Value}")) + "}";
}
