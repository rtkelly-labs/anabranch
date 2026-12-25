using System.Diagnostics;

namespace Oxbow.Core.Git;

/// <summary>
/// Runs git in one repository. Arguments are passed as a list, never through a shell, so refs and paths need no
/// quoting.
/// </summary>
public sealed class GitRepository(string directory)
{
    public string Directory { get; } = Path.GetFullPath(directory);

    private static readonly System.Text.UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);

    public GitResult TryRun(IReadOnlyList<string> args, IReadOnlyDictionary<string, string>? environment = null)
    {
        if (!System.IO.Directory.Exists(Directory))
        {
            throw new OxbowException($"'{Directory}' is not a directory");
        }

#pragma warning disable RS0030 // The git port is where Oxbow starts processes.
        var start = new ProcessStartInfo("git")
        {
            WorkingDirectory = Directory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,

            // Git writes paths, messages and file contents as UTF-8, whatever the console's code page is.
            StandardOutputEncoding = Utf8,
            StandardErrorEncoding = Utf8,
        };

        // A user's log.showSignature would put signature lines into the logs parsed here.
        start.ArgumentList.Add("-c");
        start.ArgumentList.Add("log.showSignature=false");
        foreach (var arg in args)
        {
            start.ArgumentList.Add(arg);
        }

        // Never wait for a password prompt, and keep git's messages in one language.
        start.Environment["GIT_TERMINAL_PROMPT"] = "0";
        start.Environment["LC_ALL"] = "C";
        foreach (var (key, value) in environment ?? new Dictionary<string, string>())
        {
            start.Environment[key] = value;
        }

        using var process = Process.Start(start) ?? throw new InvalidOperationException("git did not start");
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        process.WaitForExit();
        return new GitResult(process.ExitCode, output.Result, error.Result);
#pragma warning restore RS0030
    }

    public GitResult TryRun(params string[] args) => TryRun((IReadOnlyList<string>)args);

    /// <summary>Runs git and returns its output without the trailing newline; throws if it fails.</summary>
    public string Run(params string[] args) => Run(args, null);

    public string Run(IReadOnlyList<string> args, IReadOnlyDictionary<string, string>? environment)
    {
        var result = TryRun(args, environment);
        return result.ExitCode == 0 ? result.Output.TrimEnd('\n') : throw new GitException(args, result);
    }

    public IReadOnlyList<string> Lines(params string[] args) =>
        Run(args).Split('\n', StringSplitOptions.RemoveEmptyEntries);

    /// <summary>The paths git lists. The command must have <c>-z</c>: only then does git write every name as it is.</summary>
    public IReadOnlyList<string> Paths(params string[] args) =>
        Run(args).Split('\0', StringSplitOptions.RemoveEmptyEntries);

    /// <summary>The commit a revision names, or null when it names none.</summary>
    public string? TryResolve(string revision)
    {
        var result = TryRun("rev-parse", "--verify", "--quiet", revision + "^{commit}");
        return result.ExitCode == 0 ? result.Output.Trim() : null;
    }

    public string Resolve(string revision) =>
        TryResolve(revision) ?? throw new OxbowException($"'{revision}' does not name a commit");

    public string Tree(string revision) => Run("rev-parse", revision + "^{tree}");

    /// <summary>True when tracked files have no staged or unstaged changes.</summary>
    public bool IsClean() => Run("status", "--porcelain", "--untracked-files=no").Length == 0;

    /// <summary>The path git uses for a file under its own directory (worktree-aware).</summary>
    public string GitPath(string name) => Path.Combine(Directory, Run("rev-parse", "--git-path", name));

    public bool RebaseInProgress() =>
        System.IO.Directory.Exists(GitPath("rebase-merge")) || System.IO.Directory.Exists(GitPath("rebase-apply"));
}

public sealed record GitResult(int ExitCode, string Output, string Error);

public sealed class GitException(IReadOnlyList<string> args, GitResult result)
    : Exception($"git {string.Join(' ', args)} failed ({result.ExitCode}): {result.Error.Trim()}")
{
    public GitResult Result { get; } = result;
}
