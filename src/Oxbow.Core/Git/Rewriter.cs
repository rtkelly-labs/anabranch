using System.Globalization;
using System.Text;

namespace Oxbow.Core.Git;

/// <summary>A file merged during a rewrite by <c>oxbow merge-driver &lt;strategy&gt;</c> instead of by lines.</summary>
/// <param name="Path">The file, relative to the repository root.</param>
/// <param name="Strategy">The strategy, as the merge driver is given it.</param>
public sealed record DriverRule(string Path, string Strategy);

/// <summary>Where a rewrite stopped: the commit being replayed and the files that conflict.</summary>
public sealed record RewriteStop(string? Commit, string? Subject, IReadOnlyList<string> Files, string Message);

/// <summary>
/// The rebase machinery a rewrite of the stack shares: its state under <c>.git/oxbow/</c>, rerere, the merge
/// drivers, continue and abort, and what to say when it stops. <c>fold</c> and <c>order</c> use it.
/// </summary>
/// <remarks>
/// The merge configuration is given to git through the environment (<c>GIT_CONFIG_COUNT</c>), so nothing is
/// written to the repository's configuration. Because a stopped rebase continued with plain
/// <c>git rebase --continue</c> would lose it, the rewrite keeps its state and is resumed through here.
/// </remarks>
/// <param name="git">The repository.</param>
/// <param name="name">The rewrite's name, which names its state: <c>.git/oxbow/&lt;name&gt;</c>.</param>
public sealed class Rewriter(GitRepository git, string name)
{
    private string StateFile => $"oxbow/{name}";

    private string AttributesFile => $"oxbow/{name}-attributes";

    private string TodoFile => $"oxbow/{name}-todo";

    /// <summary>A copy of the state in git's own directory for the rebase, so it goes when that rebase does.</summary>
    private const string OwnerFile = "rebase-merge/oxbow";

    /// <summary>Refuses to start over another rebase or over uncommitted changes.</summary>
    public void EnsureCanStart()
    {
        if (git.RebaseInProgress())
        {
            throw new OxbowException("a rebase is already in progress: finish or abort it first");
        }

        if (!git.IsClean())
        {
            throw new OxbowException("the working tree has changes: commit them first");
        }
    }

    public bool InProgress() => File.Exists(git.GitPath(StateFile));

    /// <summary>Keeps what the rewrite needs to resume.</summary>
    public void Save(IEnumerable<string> state)
    {
        var path = git.GitPath(StateFile);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllLines(path, state);
    }

    /// <summary>What <see cref="Save"/> kept; an error when no rewrite of this name is in progress.</summary>
    public IReadOnlyList<string> Load()
    {
        var path = git.GitPath(StateFile);
        if (!File.Exists(path))
        {
            throw new OxbowException($"no {name} in progress");
        }

        return File.ReadAllLines(path);
    }

    /// <summary>Forgets the state, once the rewrite has finished.</summary>
    public void Clear()
    {
        File.Delete(git.GitPath(StateFile));
        File.Delete(git.GitPath(TodoFile));
        File.Delete(git.GitPath(AttributesFile));
    }

    /// <summary>Runs <c>git rebase</c> with these arguments, rerere on, no editor, and a merge driver per rule.</summary>
    public GitResult Rebase(IReadOnlyList<DriverRule> rules, IReadOnlyList<string> driver, params string[] args) =>
        git.TryRun(["rebase", .. args], Environment(rules, driver));

    /// <summary>
    /// Runs an interactive <c>git rebase</c> onto <paramref name="onto"/> that follows <paramref name="todo"/>, one
    /// line per step (<c>pick &lt;sha&gt;</c>, <c>fixup &lt;sha&gt;</c>), instead of the list git would write.
    /// </summary>
    /// <remarks>
    /// Git runs its sequence editor through the shell (sh, on Windows too), giving it the file to edit; the editor
    /// is <c>cp</c> from the todo written under <c>.git/oxbow/</c>. It first copies the state beside git's own, which
    /// marks the rebase as this rewrite's.
    /// </remarks>
    /// <param name="keepEmpty">Whether a step that changes nothing still makes a commit; otherwise it is dropped.</param>
    public GitResult Rebase(IReadOnlyList<DriverRule> rules, IReadOnlyList<string> driver, IEnumerable<string> todo, string onto, bool keepEmpty = true)
    {
        var path = git.GitPath(TodoFile);
        File.WriteAllLines(path, todo);
        var environment = Environment(rules, driver);
        environment["GIT_SEQUENCE_EDITOR"] =
            $"cp {ShellPath(git.GitPath(StateFile))} {ShellPath(git.GitPath(OwnerFile))} && cp {ShellPath(path)}";
        return git.TryRun(["rebase", "--interactive", keepEmpty ? "--empty=keep" : "--empty=drop", onto], environment);
    }

    /// <summary>
    /// Continues the stopped rebase with the same configuration. When the rebase is gone, finished or aborted with
    /// git itself, the rewrite is over, even if another rebase has started since: its state is forgotten and nothing
    /// is touched, since the branch may have moved on.
    /// </summary>
    public GitResult Continue(IReadOnlyList<DriverRule> rules, IReadOnlyList<string> driver)
    {
        if (OwnsRebase())
        {
            return Rebase(rules, driver, "--continue");
        }

        Clear();
        throw new OxbowException(
            $"no {name} in progress: its rebase was finished or aborted with git. The branch is as git left it, and nothing was changed");
    }

    /// <summary>Gives up the rewrite and puts the branch back where it was. A rebase it did not start is left alone.</summary>
    public void Abort()
    {
        Load();
        if (OwnsRebase())
        {
            git.Run("rebase", "--abort");
        }
        else if (git.RebaseInProgress())
        {
            Clear();
            throw new OxbowException(
                $"no {name} in progress: the rebase in progress is another one, so it was left alone. Finish or abort it with git");
        }

        Clear();
    }

    // Whether the rebase in progress is the one this rewrite started: the state names its backup, which no other has.
    private bool OwnsRebase()
    {
        var owner = git.GitPath(OwnerFile);
        return File.Exists(owner) && File.ReadAllText(owner) == File.ReadAllText(git.GitPath(StateFile));
    }

    /// <summary>Whether the rebase stopped short, for a conflict or anything else.</summary>
    /// <remarks>A rebase that failed without starting, such as one a hook refused, is an error: nothing is left to resume.</remarks>
    public bool Stopped(GitResult rebase)
    {
        if (git.RebaseInProgress())
        {
            return true;
        }

        if (rebase.ExitCode != 0)
        {
            Clear();
            throw new OxbowException($"git rebase did not run: {(rebase.Error + rebase.Output).Trim()}");
        }

        return false;
    }

    /// <summary>The commit the rebase stopped at, and the files that conflict.</summary>
    public RewriteStop DescribeStop(GitResult rebase)
    {
        var files = git.Paths("diff", "-z", "--no-relative", "--name-only", "--diff-filter=U");
        var stopped = git.GitPath("rebase-merge/stopped-sha");
        var done = git.GitPath("rebase-merge/done");
        string? commit = null;
        if (File.Exists(stopped))
        {
            commit = File.ReadAllText(stopped).Trim();
        }
        else if (File.Exists(done))
        {
            // The last line of the done list is the step that stopped: "<command> <sha> <subject>".
            commit = File.ReadAllLines(done).LastOrDefault(l => l.Split(' ').Length > 2)?.Split(' ', 3)[1];
        }

        var subject = commit != null ? git.TryRun("log", "-1", "--format=%s", commit).Output.Trim() : null;
        return new RewriteStop(commit, subject, files, (rebase.Error + rebase.Output).Trim());
    }

    // Git configuration for the rebase, given through the environment: interactive only so that --autosquash
    // applies, rerere on, and a merge driver per rule.
    private Dictionary<string, string> Environment(IReadOnlyList<DriverRule> rules, IReadOnlyList<string> driver)
    {
        var config = new List<(string Key, string Value)>
        {
            ("rerere.enabled", "true"),
            ("rerere.autoUpdate", "true"),
        };

        if (rules.Count > 0)
        {
            var attributes = new StringBuilder(UserAttributes());
            for (var i = 0; i < rules.Count; i++)
            {
                var rule = rules[i];
                attributes.Append('/').Append(Literal(rule.Path)).Append(" merge=oxbow-").Append(i).Append('\n');
                config.Add(($"merge.oxbow-{i}.name", $"oxbow {rule.Strategy}"));
                config.Add(($"merge.oxbow-{i}.driver",
                    string.Join(' ', [.. driver.Select(Quote), "merge-driver", Quote(rule.Strategy), "%O", "%A", "%B", "%P"])));
            }

            // core.attributesFile replaces the user's own, so theirs is carried over; the repository's
            // .gitattributes and info/attributes still apply on top.
            var path = git.GitPath(AttributesFile);
            File.WriteAllText(path, attributes.ToString());
            config.Add(("core.attributesFile", path));
        }

        var environment = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["GIT_SEQUENCE_EDITOR"] = ":",
            ["GIT_EDITOR"] = ":",
            ["GIT_CONFIG_COUNT"] = config.Count.ToString(CultureInfo.InvariantCulture),
        };
        for (var i = 0; i < config.Count; i++)
        {
            environment[$"GIT_CONFIG_KEY_{i}"] = config[i].Key;
            environment[$"GIT_CONFIG_VALUE_{i}"] = config[i].Value;
        }

        return environment;
    }

    private string UserAttributes()
    {
        var configured = git.TryRun("config", "--path", "core.attributesFile");
        var home = System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile);
        var xdg = System.Environment.GetEnvironmentVariable("XDG_CONFIG_HOME") is { Length: > 0 } x ? x : Path.Combine(home, ".config");

        // Git runs a rebase from the root of the working tree, so that is where a relative path starts.
        var path = configured.ExitCode == 0
            ? Path.Combine(git.Run("rev-parse", "--show-toplevel"), configured.Output.Trim())
            : Path.Combine(xdg, "git", "attributes");
        var text = File.Exists(path) ? File.ReadAllText(path) : "";
        return text.Length == 0 || text.EndsWith('\n') ? text : text + "\n";
    }

    // A path as an attributes pattern that matches only itself.
    private static string Literal(string path) =>
        string.Concat(path.Select(c => c is '*' or '?' or '[' or '\\' ? $"\\{c}" : c.ToString()));

    private static string ShellPath(string path) => Quote(path.Replace('\\', '/'));

    // Git runs a merge driver through the shell (sh, on Windows too): quote each word for it.
    private static string Quote(string word) => "'" + word.Replace("'", "'\\''", StringComparison.Ordinal) + "'";
}
