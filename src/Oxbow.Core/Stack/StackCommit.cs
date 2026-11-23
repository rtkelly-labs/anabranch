namespace Oxbow.Core.Stack;

/// <summary>One commit above the base: its hash, its subject, and every path it adds, changes or removes.</summary>
public sealed record StackCommit(string Sha, string Subject, IReadOnlyList<string> Files)
{
    /// <summary>The first ten characters of the hash, for messages.</summary>
    public string ShortSha => Sha.Length > 10 ? Sha[..10] : Sha;
}
