using Oxbow.Core.Git;

namespace Oxbow.Core.Tests.Git;

/// <summary>An empty repository in a new directory, deleted with everything beside it when the test ends.</summary>
internal sealed class TemporaryRepository : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "oxbow-tests", Guid.NewGuid().ToString("N"));

    public TemporaryRepository()
    {
        Directory = Path.Combine(_root, "repository");
        System.IO.Directory.CreateDirectory(Directory);
        Git = new GitRepository(Directory);
        Git.Run("init", "--quiet", "--initial-branch=main");
        Git.Run("config", "user.name", "Fork Maintainer");
        Git.Run("config", "user.email", "maintainer@fork.invalid");
        Git.Run("config", "core.autocrlf", "false");
        Git.Run("config", "commit.gpgsign", "false");
    }

    public string Directory { get; }

    public GitRepository Git { get; }

    /// <summary>A path beside the repository, for what must be outside it.</summary>
    public string Beside(string name) => Path.Combine(_root, name);

    public void Write(string path, string text)
    {
        var file = Path.Combine(Directory, path);
        System.IO.Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, text);
    }

    /// <summary>Writes these files and commits everything in the working tree; returns the commit.</summary>
    public string Commit(string subject, params (string Path, string Text)[] files)
    {
        foreach (var (path, text) in files)
        {
            Write(path, text);
        }

        Git.Run("add", "--all");
        Git.Run("commit", "--quiet", "--allow-empty", "-m", subject);
        return Git.Resolve("HEAD");
    }

    public void Dispose()
    {
        // Git's objects are read-only, which stops a delete on Windows.
        foreach (var file in System.IO.Directory.EnumerateFiles(_root, "*", SearchOption.AllDirectories))
        {
            File.SetAttributes(file, FileAttributes.Normal);
        }

        System.IO.Directory.Delete(_root, recursive: true);
    }
}
