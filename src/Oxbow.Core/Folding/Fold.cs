using System.Text;
using Oxbow.Core.Git;
using Oxbow.Core.Merging;

namespace Oxbow.Core.Folding;

/// <summary>What to fold: the commit the stack sits on, and how particular files merge.</summary>
/// <param name="Onto">The stack's base. Only commits above it are rewritten.</param>
/// <param name="Rules">Files merged by a strategy rather than by lines.</param>
/// <param name="Driver">The command that runs <c>oxbow merge-driver</c>: the running <c>oxbow</c>, as an argument list.</param>
public sealed record FoldOptions(string Onto, IReadOnlyList<MergeRule> Rules, IReadOnlyList<string> Driver);

/// <summary>Where a fold stopped: the commit being replayed and the files that conflict.</summary>
public sealed record FoldStop(string? Commit, string? Subject, IReadOnlyList<string> Files, string Message);

public sealed record FoldResult(string Before, string After, int Folded, int Left, bool TreeKept, FoldStop? Stopped);

/// <summary>
/// Folds the stack's <c>fixup!</c>, <c>squash!</c> and <c>amend!</c> commits into the commits they name, on the
/// same base: git's autosquash rebase, with each rule's file merged by its strategy (a git merge driver that runs
/// <c>oxbow merge-driver</c>) instead of by lines.
/// </summary>
/// <remarks>
/// A fold rearranges history without changing its result, so the stack's final tree must come out identical;
/// <see cref="FoldResult.TreeKept"/> says whether it did. The merge configuration is given to git through the
/// environment (<c>GIT_CONFIG_COUNT</c>), so nothing is written to the repository's configuration. Because a
/// stopped rebase continued with plain <c>git rebase --continue</c> would lose it, the fold keeps its state under
/// <c>.git/oxbow/</c> and is resumed with <see cref="Continue"/>.
/// </remarks>
public static class Fold
{
    private const string StateFile = "oxbow/fold";
    private const string AttributesFile = "oxbow/fold-attributes";

    private static readonly string[] Prefixes = ["fixup! ", "squash! ", "amend! "];

    public static FoldResult Start(GitRepository git, FoldOptions options)
    {
        if (git.RebaseInProgress())
        {
            throw new OxbowException("a rebase is already in progress: finish or abort it first");
        }

        if (!git.IsClean())
        {
            throw new OxbowException("the working tree has changes: commit them first");
        }

        var onto = git.Resolve(options.Onto);
        var before = git.Resolve("HEAD");
        if (git.TryRun("merge-base", "--is-ancestor", onto, before).ExitCode != 0)
        {
            throw new OxbowException($"{options.Onto} is not below HEAD: a fold keeps the stack's base");
        }

        var state = git.GitPath(StateFile);
        Directory.CreateDirectory(Path.GetDirectoryName(state)!);
        File.WriteAllLines(state, [before, onto, .. options.Rules.Select(r => r.ToString())]);

        var rebase = git.TryRun(["rebase", "--interactive", "--autosquash", "--empty=drop", onto], Environment(git, options));
        return Finish(git, before, onto, rebase);
    }

    /// <summary>Resumes a fold that stopped, once its conflict is resolved and added.</summary>
    public static FoldResult Continue(GitRepository git, IReadOnlyList<string> driver)
    {
        var (before, onto, rules) = ReadState(git);
        var rebase = git.RebaseInProgress()
            ? git.TryRun(["rebase", "--continue"], Environment(git, new FoldOptions(onto, rules, driver)))
            : new GitResult(0, "", "");
        return Finish(git, before, onto, rebase);
    }

    /// <summary>Gives up a fold and puts the branch back where it was.</summary>
    public static void Abort(GitRepository git)
    {
        ReadState(git);
        if (git.RebaseInProgress())
        {
            git.Run("rebase", "--abort");
        }

        File.Delete(git.GitPath(StateFile));
    }

    public static bool InProgress(GitRepository git) => File.Exists(git.GitPath(StateFile));

    /// <summary>The fixups above a base: commits whose subject asks to be folded into another.</summary>
    public static int Fixups(GitRepository git, string onto, string head) =>
        git.Lines("log", "--format=%s", $"{onto}..{head}")
            .Count(subject => Prefixes.Any(p => subject.StartsWith(p, StringComparison.Ordinal)));

    private static FoldResult Finish(GitRepository git, string before, string onto, GitResult rebase)
    {
        var folded = Fixups(git, onto, before);
        if (rebase.ExitCode != 0 || git.RebaseInProgress())
        {
            return new FoldResult(before, before, folded, folded, false, DescribeStop(git, rebase));
        }

        File.Delete(git.GitPath(StateFile));
        var after = git.Resolve("HEAD");
        var left = Fixups(git, onto, after);
        return new FoldResult(before, after, folded - left, left, git.Tree(before) == git.Tree(after), null);
    }

    private static (string Before, string Onto, IReadOnlyList<MergeRule> Rules) ReadState(GitRepository git)
    {
        var state = git.GitPath(StateFile);
        if (!File.Exists(state))
        {
            throw new OxbowException("no fold in progress");
        }

        var lines = File.ReadAllLines(state);
        return (lines[0], lines[1], lines[2..].Select(MergeRule.Parse).ToList());
    }

    // Git configuration for the rebase, given through the environment: interactive only so that --autosquash
    // applies, rerere on, and a merge driver per rule.
    private static Dictionary<string, string> Environment(GitRepository git, FoldOptions options)
    {
        var config = new List<(string Key, string Value)>
        {
            ("rerere.enabled", "true"),
            ("rerere.autoUpdate", "true"),
        };

        if (options.Rules.Count > 0)
        {
            var attributes = new StringBuilder(UserAttributes(git));
            for (var i = 0; i < options.Rules.Count; i++)
            {
                var rule = options.Rules[i];
                attributes.Append('/').Append(rule.Path).Append(" merge=oxbow-").Append(i).Append('\n');
                config.Add(($"merge.oxbow-{i}.name", $"oxbow {rule.Strategy}"));
                config.Add(($"merge.oxbow-{i}.driver",
                    string.Join(' ', [.. options.Driver.Select(Quote), "merge-driver", Quote(rule.Strategy), "%O", "%A", "%B", "%P"])));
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
            ["GIT_CONFIG_COUNT"] = config.Count.ToString(System.Globalization.CultureInfo.InvariantCulture),
        };
        for (var i = 0; i < config.Count; i++)
        {
            environment[$"GIT_CONFIG_KEY_{i}"] = config[i].Key;
            environment[$"GIT_CONFIG_VALUE_{i}"] = config[i].Value;
        }

        return environment;
    }

    private static string UserAttributes(GitRepository git)
    {
        var configured = git.TryRun("config", "--path", "core.attributesFile");
        var home = System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile);
        var xdg = System.Environment.GetEnvironmentVariable("XDG_CONFIG_HOME") is { Length: > 0 } x ? x : Path.Combine(home, ".config");
        var path = configured.ExitCode == 0 ? configured.Output.Trim() : Path.Combine(xdg, "git", "attributes");
        var text = File.Exists(path) ? File.ReadAllText(path) : "";
        return text.Length == 0 || text.EndsWith('\n') ? text : text + "\n";
    }

    // Git runs a merge driver through the shell (sh, on Windows too): quote each word for it.
    private static string Quote(string word) => "'" + word.Replace("'", "'\\''", StringComparison.Ordinal) + "'";

    private static FoldStop DescribeStop(GitRepository git, GitResult rebase)
    {
        var files = git.Lines("diff", "--name-only", "--diff-filter=U");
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
        return new FoldStop(commit, subject, files, (rebase.Error + rebase.Output).Trim());
    }
}
