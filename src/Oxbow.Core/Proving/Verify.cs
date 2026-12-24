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

                foreach (var file in code)
                {
                    var source = Path.Combine(without, file);
                    var target = Path.Combine(with, file);
                    if (File.Exists(source))
                    {
                        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                        File.Copy(source, target, overwrite: true);
                    }
                    else if (File.Exists(target))
                    {
                        File.Delete(target);
                    }
                }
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

    private static string Count(int files) => files == 1 ? "1 file" : $"{files} files";

    private static bool IsUnder(string file, string directory) =>
        file.StartsWith(directory.TrimEnd('/') + "/", StringComparison.Ordinal);

    private static string Worktree(GitRepository git, string scratch, string at)
    {
        var path = Path.Combine(scratch, "oxbow-verify-" + Guid.NewGuid().ToString("n")[..12]);
        git.Run("worktree", "add", "--quiet", "--detach", path, at);
        return path;
    }

    private static void Remove(GitRepository git, string path)
    {
        git.TryRun("worktree", "remove", "--force", path);
        git.TryRun("worktree", "prune");
    }
}
