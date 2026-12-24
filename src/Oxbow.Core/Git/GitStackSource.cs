using Oxbow.Core.Stack;

namespace Oxbow.Core.Git;

/// <summary>The stack as git has it.</summary>
public sealed class GitStackSource(GitRepository git) : IStackSource
{
    // Paths as they are, not quoted, and a rename as the two paths it touches.
    private static readonly string[] Log =
        ["-c", "core.quotePath=false", "log", "--reverse", "--no-merges", "--no-renames", "--name-only"];

    public string Resolve(string revision) => git.Resolve(revision);

    public string MergeBase(string a, string b) => git.Run("merge-base", a, b);

    public IReadOnlyList<StackCommit> CommitsBetween(string stackBase, string head)
    {
        // \x1e starts a commit and \x1f ends its hash; --name-only lists its files after the subject.
        string[] args = [.. Log, "--format=%x1e%H%x1f%s", $"{stackBase}..{head}"];
        var commits = new List<StackCommit>();
        foreach (var entry in git.Run(args).Split('\x1e', StringSplitOptions.RemoveEmptyEntries))
        {
            var lines = entry.Split('\n');
            var header = lines[0].Split('\x1f', 2);
            commits.Add(new StackCommit(header[0], header[1], [.. lines.Skip(1).Where(line => line.Length > 0)]));
        }

        return commits;
    }

    public IReadOnlyList<string> MergesBetween(string stackBase, string head) =>
        git.Lines("rev-list", "--reverse", "--merges", $"{stackBase}..{head}");

    public IReadOnlyDictionary<string, string> FilesUnder(string revision, string directory)
    {
        var files = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var path in git.Lines("-c", "core.quotePath=false", "ls-tree", "--full-tree", "-r", "--name-only", revision, "--", directory))
        {
            string[] args = ["cat-file", "blob", $"{revision}:{path}"];
            var result = git.TryRun(args);
            files[path] = result.ExitCode == 0 ? result.Output : throw new GitException(args, result);
        }

        return files;
    }

    public IReadOnlySet<string> Paths(string revision) =>
        git.Lines("-c", "core.quotePath=false", "ls-tree", "--full-tree", "-r", "--name-only", revision)
            .ToHashSet(StringComparer.Ordinal);
}
