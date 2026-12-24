using Oxbow.Core.Git;
using Oxbow.Core.Proving;
using Oxbow.Core.Stack;
using Oxbow.Core.Tests.Git;

namespace Oxbow.Core.Tests.Proving;

[TestClass]
public sealed class VerifyTests
{
    private const string Record = "---\nslug: fix_a_thing\ntitle: T\nstatus: fork-only\nkind: code\n---\n";

    private static VerifyResult Run(TemporaryRepository repository, Func<string, int> tests, string? scratch = null) =>
        Verify.Run(
            repository.Git,
            StackSnapshot.Load(new GitStackSource(repository.Git), new StackSettings("upstream", "fork")),
            "fix_a_thing",
            new VerifyOptions(["tests"], tests, scratch ?? repository.Beside("scratch")));

    private static int Worktrees(TemporaryRepository repository) =>
        repository.Git.Lines("worktree", "list", "--porcelain").Count(line => line.StartsWith("worktree ", StringComparison.Ordinal));

    [TestMethod]
    [DataRow("src/parser", "src/parser/main.cs")]
    [DataRow("src/parser/main.cs", "src/parser")]
    public void AFileAndADirectoryMayReplaceEachOther(string was, string becomes)
    {
        using var repository = new TemporaryRepository();
        repository.Commit("start", (was, "old"));
        repository.Git.Run("branch", "upstream");
        repository.Git.Run("rm", "--quiet", was);
        repository.Commit("fork(fix_a_thing): Fix", (becomes, "new"), ("changes/fix_a_thing.md", Record));

        // The tests build something beside the code, as real ones do.
        var result = Run(repository, tree =>
        {
            var passes = File.Exists(Path.Combine(tree, becomes));
            if (passes && Directory.Exists(Path.Combine(tree, "src/parser")))
            {
                File.WriteAllText(Path.Combine(tree, "src/parser/main.o"), "");
            }

            return passes || !File.Exists(Path.Combine(tree, was)) ? 0 : 1;
        });

        Assert.AreEqual(VerifyOutcome.Proven, result.Outcome, result.Detail);
    }

    [TestMethod]
    public void AScratchDirectoryIsReadFromTheProcessesDirectory()
    {
        using var repository = Simple();
        var scratch = Path.GetRelativePath(Environment.CurrentDirectory, repository.Beside("scratch"));

        Assert.AreEqual(VerifyOutcome.Proven, Run(repository, Tests, scratch).Outcome);
    }

    [TestMethod]
    public void AWorktreeWhoseHookFailedIsRemoved()
    {
        using var repository = Simple();
        repository.Write(".git/hooks/post-checkout", "#!/bin/sh\nexit 1\n");
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(Path.Combine(repository.Directory, ".git/hooks/post-checkout"), UnixFileMode.UserRead | UnixFileMode.UserExecute);
        }

        Assert.ThrowsExactly<GitException>(() => Run(repository, Tests));

        Assert.AreEqual(1, Worktrees(repository));
        Assert.IsEmpty(Directory.EnumerateFileSystemEntries(repository.Beside("scratch")));
    }

    [TestMethod]
    public void AFixupThatNamesItsChangeByHashMustBeFoldedFirst()
    {
        using var repository = Simple();
        repository.Commit("fixup! " + repository.Git.Resolve("HEAD")[..8], ("src/a.cs", "newer"));

        var error = Assert.ThrowsExactly<OxbowException>(() => Run(repository, Tests));

        Assert.Contains("fold it before verifying", error.Message);
    }

    private static TemporaryRepository Simple()
    {
        var repository = new TemporaryRepository();
        repository.Commit("start", ("src/a.cs", "old"));
        repository.Git.Run("branch", "upstream");
        repository.Commit("fork(fix_a_thing): Fix", ("src/a.cs", "new"), ("changes/fix_a_thing.md", Record));
        return repository;
    }

    private static int Tests(string tree) => File.ReadAllText(Path.Combine(tree, "src/a.cs")) == "new" ? 0 : 1;
}
