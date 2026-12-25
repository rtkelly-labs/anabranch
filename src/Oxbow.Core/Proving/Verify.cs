using Oxbow.Core.Folding;
using Oxbow.Core.Git;
using Oxbow.Core.Records;
using Oxbow.Core.Stack;

namespace Oxbow.Core.Proving;

/// <summary>How proving one change ended. Only the first two pass.</summary>
public enum VerifyOutcome
{
    /// <summary>The tests pass with the change, and fail without its code.</summary>
    Proven,

    /// <summary>The tests pass with the change; its evidence is a benchmark, or it changes tests only.</summary>
    Passes,

    /// <summary>The change does not apply on the base with what its <c>depends_on</c> names.</summary>
    DoesNotApply,

    /// <summary>The tests fail on the change alone.</summary>
    Fails,

    /// <summary>The tests still pass without the change's code: nothing tests it.</summary>
    Untested,
}

public sealed record VerifyResult(string Slug, VerifyOutcome Outcome, string Detail)
{
    public bool Ok => Outcome is VerifyOutcome.Proven or VerifyOutcome.Passes;
}

/// <param name="TestPaths">Where the tests are, from the repository root: a file under one is not the change's code.</param>
/// <param name="RunTests">Runs the fork's tests in a working tree and returns their exit code.</param>
/// <param name="Scratch">A directory the working trees are made under.</param>
public sealed record VerifyOptions(IReadOnlyList<string> TestPaths, Func<string, int> RunTests, string Scratch);

/// <summary>
/// Proves a code change on its own (<see cref="Isolation"/>): the tests pass on the base with its dependencies and
/// the change, and fail once the change's code, its files outside the tests, is put back as it was without it. So
/// the change is what makes its tests pass. A change whose record says <c>evidence: benchmark</c>, or that changes
/// tests only, is only required to pass.
/// </summary>
public static class Verify
{
    /// <summary>The changes that can be proven: those whose record says <c>kind: code</c>, in stack order.</summary>
    public static IReadOnlyList<string> CodeChanges(StackSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        return [.. snapshot.Commits
            .Select(commit => snapshot.SubjectOf(commit))
            .OfType<ChangeSubject>()
            .Select(change => change.Slug)
            .Distinct(StringComparer.Ordinal)
            .Where(slug => snapshot.Records.TryGetValue(slug, out var record) && record.Kind == ChangeKind.Code)];
    }

    public static VerifyResult Run(GitRepository git, StackSnapshot snapshot, string slug, VerifyOptions options)
    {
        ArgumentNullException.ThrowIfNull(git);
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(options);
        if (!snapshot.Records.TryGetValue(slug, out var record) || record.Kind != ChangeKind.Code)
        {
            throw new OxbowException($"{snapshot.Settings.Prefix}({slug}) is not a code change in the stack");
        }

        // Folding finds a fixup's change by hash too; here it would silently be left out of the change it fixes.
        if (snapshot.Commits.FirstOrDefault(commit => snapshot.SubjectOf(commit) is OtherSubject && FoldPlan.IsFixup(commit.Subject)) is { } unnamed)
        {
            throw new OxbowException($"{unnamed.ShortSha} '{unnamed.Subject}' does not name its change by slug: fold it before verifying");
        }

        var changes = snapshot.Settings.ChangesDirectory;
        var commits = Isolation.WithDependencies(snapshot, slug);
        var own = commits.Where(commit => Isolation.SlugOf(snapshot, commit) == slug).ToList();
        var with = Worktree(git, options.Scratch, snapshot.Base);
        try
        {
            var tree = new GitRepository(with);
            if (commits.FirstOrDefault(commit => !Isolation.Replay(tree, commit, changes)) is { } blocking)
            {
                return new VerifyResult(slug, VerifyOutcome.DoesNotApply, $"'{blocking.Subject}' does not apply on the base with its depends_on");
            }

            if (options.RunTests(with) != 0)
            {
                return new VerifyResult(slug, VerifyOutcome.Fails, "the tests fail on the change alone");
            }

            if (record.Evidence == ChangeEvidence.Benchmark)
            {
                return new VerifyResult(slug, VerifyOutcome.Passes, "passes on its own (evidence: benchmark)");
            }

            var code = own.SelectMany(commit => commit.Files)
                .Where(file => !IsUnder(file, changes) && !options.TestPaths.Any(tests => IsUnder(file, tests)))
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal)
                .ToList();
            if (code.Count == 0)
            {
                return new VerifyResult(slug, VerifyOutcome.Passes, "passes on its own (tests only)");
            }

            // The code as it is without this change: the same replay less the change and its fixups, so its
            // dependencies, and their fixups wherever they sit in the stack, stay.
            var without = Worktree(git, options.Scratch, snapshot.Base);
            try
            {
                var bare = new GitRepository(without);
                if (commits.Except(own).FirstOrDefault(commit => !Isolation.Replay(bare, commit, changes)) is { } stuck)
                {
                    return new VerifyResult(slug, VerifyOutcome.DoesNotApply, $"'{stuck.Subject}' does not apply without the change");
                }

                Restore(code, without, with);
            }
            finally
            {
                Remove(git, without);
            }

            return options.RunTests(with) != 0
                ? new VerifyResult(slug, VerifyOutcome.Proven, $"passes, and fails without its code ({Count(code.Count)})")
                : new VerifyResult(slug, VerifyOutcome.Untested, $"the tests still pass without its code: {string.Join(", ", code)}");
        }
        finally
        {
            Remove(git, with);
        }
    }

    /// <summary>Puts files back as they are in <paramref name="from"/>: copied, or deleted when it has none.</summary>
    private static void Restore(IReadOnlyList<string> files, string from, string to)
    {
        // Every one is deleted first, so a file and a directory of the same name never meet.
        foreach (var target in files.Select(file => Path.Combine(to, file)).Where(File.Exists))
        {
            File.Delete(target);
        }

        foreach (var file in files.Where(file => File.Exists(Path.Combine(from, file))))
        {
            var target = Path.Combine(to, file);
            if (Directory.Exists(target))
            {
                // The change made this file a directory; what is left in it, such as build output, goes with it.
                Directory.Delete(target, recursive: true);
            }

            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(Path.Combine(from, file), target);
        }
    }

    private static string Count(int files) => files == 1 ? "1 file" : $"{files} files";

    private static bool IsUnder(string file, string directory) =>
        file.StartsWith(directory.TrimEnd('/') + "/", StringComparison.Ordinal);

    private static string Worktree(GitRepository git, string scratch, string at)
    {
        // A full path: git would read a relative one from the repository, and the rest of this from the process.
        var path = Path.GetFullPath(Path.Combine(scratch, "oxbow-verify-" + Guid.NewGuid().ToString("n")[..12]));
        try
        {
            git.Run("worktree", "add", "--quiet", "--detach", path, at);
            return path;
        }
        catch (GitException)
        {
            // Git keeps the working tree when only its post-checkout hook failed.
            Remove(git, path);
            throw;
        }
    }

    private static void Remove(GitRepository git, string path)
    {
        git.TryRun("worktree", "remove", "--force", path);
        git.TryRun("worktree", "prune");
    }
}
