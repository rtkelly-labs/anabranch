using Oxbow.Core.Git;
using Oxbow.Core.Stack;

namespace Oxbow.Core.Proving;

/// <summary>
/// A change on its own: the base, then what its <c>depends_on</c> needs, then the change, without the records.
/// That is the change as upstream would get it, and what <see cref="Verify"/> tests.
/// </summary>
public static class Isolation
{
    /// <summary>
    /// A change's commits and those of everything its <c>depends_on</c> needs, transitively, in stack order, with
    /// their pending fixups, so a fix counts before it is folded.
    /// </summary>
    public static IReadOnlyList<StackCommit> WithDependencies(StackSnapshot snapshot, string slug)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        var wanted = new HashSet<string>(StringComparer.Ordinal) { slug };
        var todo = new Queue<string>();
        todo.Enqueue(slug);
        while (todo.TryDequeue(out var next))
        {
            if (!snapshot.Records.TryGetValue(next, out var record))
            {
                continue;
            }

            foreach (var dependency in record.DependsOn.Where(wanted.Add))
            {
                todo.Enqueue(dependency);
            }
        }

        return [.. snapshot.Commits.Where(commit => SlugOf(snapshot, commit) is { } named && wanted.Contains(named))];
    }

    /// <summary>The change a commit belongs to, as the change itself or a fixup of it; null for any other commit.</summary>
    public static string? SlugOf(StackSnapshot snapshot, StackCommit commit)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        return snapshot.SubjectOf(commit) switch
        {
            ChangeSubject change => change.Slug,
            FixupSubject fixup => fixup.Slug,
            _ => null,
        };
    }

    /// <summary>
    /// Applies one stack commit to a working tree without its records, keeping its message, author and committer.
    /// False when it does not apply; the tree is then put back as it was.
    /// </summary>
    public static bool Replay(GitRepository tree, StackCommit commit, string changesDirectory)
    {
        ArgumentNullException.ThrowIfNull(tree);
        ArgumentNullException.ThrowIfNull(commit);
        ArgumentNullException.ThrowIfNull(changesDirectory);
        var records = changesDirectory.TrimEnd('/') + "/";
        if (commit.Files.Count > 0 && commit.Files.All(file => file.StartsWith(records, StringComparison.Ordinal)))
        {
            return true; // only records: nothing to apply
        }

        if (tree.TryRun("cherry-pick", "--no-commit", commit.Sha).ExitCode != 0 && !OnlyRecordsConflict(tree, records))
        {
            tree.TryRun("cherry-pick", "--abort");
            tree.TryRun("reset", "--quiet", "--hard");
            return false;
        }

        // A commit that edits a record finds none here, which conflicts; the records are dropped either way.
        tree.Run("rm", "-r", "--quiet", "--cached", "--ignore-unmatch", "--", changesDirectory);
        var directory = Path.Combine(tree.Directory, changesDirectory);
        if (Directory.Exists(directory))
        {
            Directory.Delete(directory, recursive: true);
        }

        var committer = tree.Run("log", "-1", "--format=%cn%x00%ce%x00%cI", commit.Sha).Split('\0');
        tree.Run(
            ["commit", "--quiet", "--allow-empty", "--no-verify", "--reuse-message=" + commit.Sha],
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["GIT_COMMITTER_NAME"] = committer[0],
                ["GIT_COMMITTER_EMAIL"] = committer[1],
                ["GIT_COMMITTER_DATE"] = committer[2],
            });
        return true;
    }

    private static bool OnlyRecordsConflict(GitRepository tree, string records)
    {
        var conflicted = tree.Lines("-c", "core.quotePath=false", "diff", "--name-only", "--diff-filter=U");
        return conflicted.Count > 0 && conflicted.All(file => file.StartsWith(records, StringComparison.Ordinal));
    }
}
