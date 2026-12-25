using Oxbow.Core.Stack;

namespace Oxbow.Core.Git;

/// <summary>The stack as git has it.</summary>
public sealed class GitStackSource(GitRepository git) : IStackSource
{
    // Paths as they are (-z) and from the root, whatever the user's configuration; a rename as the two paths it touches.
    private static readonly string[] Log =
        ["log", "-z", "--reverse", "--no-merges", "--no-renames", "--no-relative", "--name-only"];

    public string Resolve(string revision) => git.Resolve(revision);

    public string MergeBase(string a, string b) => git.Run("merge-base", a, b);

    public IReadOnlyList<StackCommit> CommitsBetween(string stackBase, string head)
    {
        // \x1e starts a commit, \x1f ends its hash and NUL its subject. Its files follow on the next line, each ended by NUL.
        string[] args = [.. Log, "--format=%x1e%H%x1f%s", $"{stackBase}..{head}"];
        var commits = new List<StackCommit>();
        foreach (var entry in git.Run(args).Split('\x1e', StringSplitOptions.RemoveEmptyEntries))
        {
            var end = entry.IndexOf('\0', StringComparison.Ordinal);
            var header = entry[..end].Split('\x1f', 2);
            var files = entry[(end + 1)..];
            commits.Add(new StackCommit(
                header[0],
                header[1],
                (files.StartsWith('\n') ? files[1..] : files).Split('\0', StringSplitOptions.RemoveEmptyEntries)));
        }

        return commits;
    }

    public IReadOnlyList<string> MergesBetween(string stackBase, string head) =>
        git.Lines("rev-list", "--reverse", "--merges", $"{stackBase}..{head}");

    public IReadOnlyDictionary<string, string> FilesUnder(string revision, string directory)
    {
        var files = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var path in git.Paths("ls-tree", "-z", "--full-tree", "-r", "--name-only", revision, "--", directory))
        {
            string[] args = ["cat-file", "blob", $"{revision}:{path}"];
            var result = git.TryRun(args);
            files[path] = result.ExitCode == 0 ? result.Output : throw new GitException(args, result);
        }

        return files;
    }

    public IReadOnlySet<string> Paths(string revision) =>
        git.Paths("ls-tree", "-z", "--full-tree", "-r", "--name-only", revision)
            .ToHashSet(StringComparer.Ordinal);
}
