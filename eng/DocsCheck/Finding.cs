namespace DocsCheck;

/// <summary>One problem in one file. <see cref="Path"/> is relative to the repository root, with forward slashes.</summary>
internal sealed record Finding(string Path, int Line, string Message)
{
    public override string ToString() => $"{Path}:{Line}: {Message}";
}
