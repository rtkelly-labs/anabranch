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

    /// <summary>
    /// Writes a backup of <paramref name="head"/> and returns its name. Two rewrites in the same second, such as
    /// <c>adopt-records</c> then <c>order</c> in a script, get <c>-2</c>, <c>-3</c> and so on, since a backup is
    /// never overwritten.
    /// </summary>
    public static string Create(GitRepository git, string head, TimeProvider clock, string reason)
    {
        ArgumentNullException.ThrowIfNull(git);
        ArgumentNullException.ThrowIfNull(clock);
        var first = Ref(clock.GetUtcNow());
        for (var attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            var name = attempt == 1 ? first : $"{first}-{attempt.ToString(CultureInfo.InvariantCulture)}";
            if (git.TryResolve(name) is not null)
            {
                continue;
            }

            // The empty old value makes git refuse a ref that appeared since the check.
            var created = git.TryRun("update-ref", "-m", $"oxbow {reason}: backup", name, head, "");
            if (created.ExitCode == 0)
            {
                return name;
            }

            if (git.TryResolve(name) is null)
            {
                throw new OxbowException($"cannot write the backup {name}: {created.Error.Trim()}");
            }
        }

        throw new OxbowException($"cannot write a backup: {first} and its next {MaxAttempts - 1} names are taken");
    }

    private const int MaxAttempts = 100;
}
