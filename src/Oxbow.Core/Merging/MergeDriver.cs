using Oxbow.Core.Git;

namespace Oxbow.Core.Merging;

/// <summary>
/// Git's side of a merge rule: git calls it with the ancestor's, ours and theirs' versions of a file, and the
/// merged file is written over ours. A file the strategy declines is merged by lines instead, so the result is
/// never worse than git's own merge; a conflict leaves git's conflict markers for a person to resolve.
/// </summary>
public static class MergeDriver
{
    /// <summary>Merges into <paramref name="ours"/>; true when clean. Explains what it did on <paramref name="log"/>.</summary>
    public static bool Run(string strategy, string ancestor, string ours, string theirs, string path, TextWriter log)
    {
        var valueFields = MergeRule.ParseStrategy(strategy);
        var result = KeyedLinesMerge.Merge(File.ReadAllText(ancestor), File.ReadAllText(ours), File.ReadAllText(theirs), valueFields);
        if (result.Merged is { } merged)
        {
            File.WriteAllText(ours, merged);
            return true;
        }

        foreach (var conflict in result.Conflicts)
        {
            log.WriteLine($"{path}: {conflict}");
        }

        if (result.NotKeyed is { } reason)
        {
            log.WriteLine($"{path}: merged by lines, because {reason}");
        }

        // git merge-file writes the line merge, with conflict markers, over ours; it exits with the conflict count.
        var git = new GitRepository(Path.GetDirectoryName(Path.GetFullPath(ours))!);
        var lines = git.TryRun("merge-file", "-L", "ours", "-L", "ancestor", "-L", "theirs", Path.GetFullPath(ours), Path.GetFullPath(ancestor), Path.GetFullPath(theirs));
        return lines.ExitCode == 0 && result.Conflicts.Count == 0;
    }
}
