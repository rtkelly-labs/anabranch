namespace Oxbow.Core.Stack;

/// <summary>
/// Everything the stack's rules read from a repository. <c>GitStackSource</c> reads git; tests use a fake in
/// memory. Revisions are anything git can resolve; results name commits by their full hash.
/// </summary>
public interface IStackSource
{
    /// <summary>The commit a revision names. Throws <see cref="OxbowException"/> when it names none.</summary>
    string Resolve(string revision);

    /// <summary>The best common ancestor of two commits.</summary>
    string MergeBase(string a, string b);

    /// <summary>The commits reachable from <paramref name="head"/> but not <paramref name="stackBase"/>, oldest first, without merges.</summary>
    IReadOnlyList<StackCommit> CommitsBetween(string stackBase, string head);

    /// <summary>The merge commits between the two, oldest first.</summary>
    IReadOnlyList<string> MergesBetween(string stackBase, string head);

    /// <summary>Every file under a directory at a revision, by its path from the repository root, with its text.</summary>
    IReadOnlyDictionary<string, string> FilesUnder(string revision, string directory);

    /// <summary>Every file's path at a revision.</summary>
    IReadOnlySet<string> Paths(string revision);
}
