namespace Oxbow.Core;

/// <summary>
/// Where a stack is and how its commits are named. The command's options fill it today; <c>oxbow.toml</c> will
/// later. There are no defaults for a particular fork.
/// </summary>
/// <param name="Upstream">Upstream's branch or commit. The stack starts at its merge base with the head.</param>
/// <param name="Prefix">The word before the slug in a change's subject: <c>&lt;prefix&gt;(&lt;slug&gt;): title</c>.</param>
public sealed record StackSettings(string Upstream, string Prefix)
{
    /// <summary>The stack's top.</summary>
    public string Head { get; init; } = "HEAD";

    /// <summary>Where the records are, from the repository root.</summary>
    public string ChangesDirectory { get; init; } = "changes";
}
