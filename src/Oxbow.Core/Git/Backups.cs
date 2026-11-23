using System.Globalization;

namespace Oxbow.Core.Git;

/// <summary>
/// The stack as it was before a rewrite: <c>refs/oxbow/backup/&lt;time&gt;</c>, written by every command that
/// rewrites, first. They stay local and are never overwritten.
/// </summary>
public static class Backups
{
    /// <summary>The name of the backup ref for a time: <c>refs/oxbow/backup/yyyyMMddTHHmmssZ</c>, in UTC.</summary>
    public static string Ref(DateTimeOffset time) =>
        "refs/oxbow/backup/" + time.UtcDateTime.ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture);

    /// <summary>Writes a backup of <paramref name="head"/> and returns its name; refuses one that already exists.</summary>
    public static string Create(GitRepository git, string head, TimeProvider clock, string reason)
    {
        ArgumentNullException.ThrowIfNull(git);
        ArgumentNullException.ThrowIfNull(clock);
        var name = Ref(clock.GetUtcNow());
        var created = git.TryRun("update-ref", "-m", $"oxbow {reason}: backup", name, head, "");
        if (created.ExitCode != 0)
        {
            throw new OxbowException($"cannot write the backup {name}: {created.Error.Trim()}");
        }

        return name;
    }
}
