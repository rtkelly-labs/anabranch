using System.Text;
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
        var (oursText, encoding) = Read(ours);
        var (ancestorText, theirsText) = (Read(ancestor).Text, Read(theirs).Text);
        var result = ancestorText is null || oursText is null || theirsText is null
            ? KeyedMergeResult.Declined("it is not UTF-8")
            : KeyedLinesMerge.Merge(ancestorText, oursText, theirsText, valueFields);
        if (result.Merged is { } merged)
        {
            File.WriteAllText(ours, merged, encoding);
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
        if (lines.ExitCode == 0 && result.Conflicts.Count > 0)
        {
            // The lines merged, but the keys conflict: the line merge would hide it (the same key twice, say). Both
            // sides are left whole between markers, so the conflict cannot be added by mistake.
            File.WriteAllText(ours, $"<<<<<<< ours\n{Terminated(oursText!)}=======\n{Terminated(theirsText!)}>>>>>>> theirs\n", encoding);
            return false;
        }

        return lines.ExitCode == 0;
    }

    /// <summary>A file's text, null when it is not UTF-8, and the encoding that writes it back: with a byte order mark if it had one.</summary>
    private static (string? Text, UTF8Encoding Encoding) Read(string path)
    {
        var bytes = File.ReadAllBytes(path);
        var marked = bytes.AsSpan().StartsWith(Encoding.UTF8.Preamble);
        var encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: marked, throwOnInvalidBytes: true);
        try
        {
            return (encoding.GetString(bytes.AsSpan(marked ? encoding.Preamble.Length : 0)), encoding);
        }
        catch (DecoderFallbackException)
        {
            return (null, encoding);
        }
    }

    private static string Terminated(string text) => text.Length == 0 || text.EndsWith('\n') ? text : text + "\n";
}
