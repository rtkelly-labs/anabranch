using System.Text.Json;

namespace Oxbow.Dogfood.Tests;

/// <summary>
/// Oxbow on a real fork's history, as its maintainer runs it. Each test takes a pinned commit of every fork under
/// <c>Forks/</c> and holds the commands to what a maintainer relies on: a rewrite never changes the final tree,
/// keeps who wrote what, leaves a backup, and ends with a stack <c>oxbow check</c> passes.
/// </summary>
[TestClass]
public sealed class ForkTests
{
    public static IEnumerable<object[]> Forks =>
        Directory.EnumerateDirectories(Path.Combine(AppContext.BaseDirectory, "Forks"))
            .Select(directory => new object[] { Path.GetFileName(directory) });

    [AssemblyCleanup]
    public static void Cleanup() => DogfoodFork.Cleanup();

    [TestMethod]
    [DynamicData(nameof(Forks))]
    public void TheStackPassesCheckAndIsListed(string name)
    {
        var fork = DogfoodFork.Load(name);
        var repo = DogfoodFork.At(fork, fork.Stack.Head);

        var check = repo.Oxbow(["check", "--json", .. repo.StackOptions]);
        var status = repo.Oxbow(["status", "--json", .. repo.StackOptions]);
        var list = repo.Oxbow(["verify", "--list", .. repo.StackOptions]);

        Assert.AreEqual(0, check.ExitCode, check.ToString());
        using var checkJson = JsonDocument.Parse(check.Output);
        Assert.AreEqual(fork.Stack.Changes, checkJson.RootElement.GetProperty("changes").GetInt32());
        Assert.AreEqual(0, status.ExitCode, status.ToString());
        Assert.HasCount(fork.Stack.Changes, Changes(status));
        Assert.AreEqual(0, list.ExitCode, list.ToString());
        using var listJson = JsonDocument.Parse(list.Output);
        Assert.AreEqual(fork.Stack.CodeChanges, listJson.RootElement.GetArrayLength());
        Assert.DoesNotContain("\n", list.Output.TrimEnd(), "verify --list is one line, for a CI job's output");
    }

    [TestMethod]
    [DynamicData(nameof(Forks))]
    public void AStackInOrderWithNothingToFoldIsLeftAlone(string name)
    {
        var fork = DogfoodFork.Load(name);
        var repo = DogfoodFork.At(fork, fork.Stack.Head);

        var order = repo.Oxbow(["order", "--plain", .. repo.StackOptions, .. repo.MergeOptions]);
        var fold = repo.Oxbow(["fold", "--plain", "--repo", repo.Directory, "--onto", fork.Base, .. repo.MergeOptions]);

        Assert.AreEqual(0, order.ExitCode, order.ToString());
        Assert.AreEqual(0, fold.ExitCode, fold.ToString());
        Assert.AreEqual(fork.Stack.Head, repo.Head, "nothing was out of order and nothing waited to be folded");
        Assert.IsEmpty(repo.Git("status", "--porcelain"));
    }

    [TestMethod]
    [DynamicData(nameof(Forks))]
    public void ChangesPutOutOfOrderArePutBack(string name)
    {
        var fork = DogfoodFork.Load(name);
        var repo = DogfoodFork.At(fork, fork.Stack.Head);
        var original = repo.Subjects();
        var authors = repo.Authors();
        var swapped = SwapIndependentNeighbours(repo, window: 12, pairs: 2);
        Assert.IsGreaterThan(0, swapped, "the top of the stack has two neighbours that do not depend on each other");
        var scrambled = repo.Head;
        Assert.AreEqual(repo.Tree(fork.Stack.Head), repo.Tree(scrambled), "the swap itself keeps the tree");

        var before = repo.Oxbow(["check", "--plain", .. repo.StackOptions]);
        var order = repo.Oxbow(["order", "--plain", .. repo.StackOptions, .. repo.MergeOptions]);
        var after = repo.Oxbow(["check", "--plain", .. repo.StackOptions]);

        Assert.AreEqual(1, before.ExitCode, before.ToString());
        Assert.Contains("[out-of-order]", before.Output);
        Assert.AreEqual(0, order.ExitCode, order.ToString());
        Assert.AreEqual(0, after.ExitCode, after.ToString());
        CollectionAssert.AreEqual(original, repo.Subjects());
        AssertRewriteKept(repo, scrambled, authors);
    }

    [TestMethod]
    [DynamicData(nameof(Forks))]
    public void FixupsMergedThroughPullRequestsFoldIntoTheirChanges(string name)
    {
        var fork = DogfoodFork.Load(name);
        var repo = DogfoodFork.At(fork, fork.Stack.Head);
        var original = repo.Subjects();
        var authors = repo.Authors();

        // A fix to the first, a middle and the last change, each as GitHub leaves a squash-merged pull request.
        var targets = new[] { original[0], original[original.Length / 2], original[^1] }.Distinct(StringComparer.Ordinal).ToArray();
        for (var i = 0; i < targets.Length; i++)
        {
            var slug = targets[i][(fork.Prefix.Length + 1)..targets[i].IndexOf(')', StringComparison.Ordinal)];
            File.AppendAllText(Path.Combine(repo.Directory, "changes", slug + ".md"), $"\nA note added by a fixup ({i}).\n");
            repo.Git("commit", "--quiet", "--all", "-m", $"fixup! {targets[i]} (#{9000 + i})");
        }

        var withFixups = repo.Head;
        var before = repo.Oxbow(["check", "--plain", .. repo.StackOptions]);
        var fold = repo.Oxbow(["fold", "--plain", "--repo", repo.Directory, "--onto", fork.Base, .. repo.MergeOptions]);
        var after = repo.Oxbow(["check", "--plain", .. repo.StackOptions]);

        Assert.AreEqual(0, before.ExitCode, before.ToString());
        Assert.Contains("notice [fixup-pending]", before.Output);
        Assert.AreEqual(0, fold.ExitCode, fold.ToString());
        Assert.AreEqual(0, after.ExitCode, after.ToString());
        Assert.DoesNotContain("[fixup-pending]", after.Output);
        CollectionAssert.AreEqual(original, repo.Subjects());
        AssertRewriteKept(repo, withFixups, authors);
    }

    [TestMethod]
    [DynamicData(nameof(Forks))]
    public void AChangeIsProvenAloneAndNothingIsLeftBehind(string name)
    {
        var fork = DogfoodFork.Load(name);
        var repo = DogfoodFork.At(fork, fork.Stack.Head);
        var probe = fork.Stack.Probe;

        var verify = repo.Oxbow([
            "verify", "--plain", .. repo.StackOptions, "--change", probe.Change, "--tests", probe.Tests,
            "--", "git", "grep", "-q", probe.Text, "--", probe.File]);

        Assert.AreEqual(0, verify.ExitCode, verify.ToString());
        Assert.Contains($"proven {fork.Prefix}({probe.Change})", verify.Output);
        Assert.AreEqual(fork.Stack.Head, repo.Head);
        Assert.HasCount(1, repo.Lines("worktree", "list"), "verify removes the working trees it made");
        Assert.IsEmpty(repo.Git("status", "--porcelain"));
    }

    /// <summary>The fork's own test suite proves a change. Minutes, and it needs the fork's toolchain: by request.</summary>
    [TestMethod]
    [DynamicData(nameof(Forks))]
    public void TheForksOwnTestsProveAChange(string name)
    {
        if (Environment.GetEnvironmentVariable("OXBOW_DOGFOOD_PROOF") != "1")
        {
            Assert.Inconclusive("Set OXBOW_DOGFOOD_PROOF=1 to run the fork's own tests.");
        }

        var fork = DogfoodFork.Load(name);
        var repo = DogfoodFork.At(fork, fork.Stack.Head);
        var proof = fork.Stack.Proof;

        var verify = repo.Oxbow([
            "verify", "--plain", .. repo.StackOptions, "--change", proof.Change, "--tests", proof.Tests, "--", .. proof.Command]);

        Assert.AreEqual(0, verify.ExitCode, verify.ToString());
        Assert.Contains($"proven {fork.Prefix}({proof.Change})", verify.Output);
    }

    [TestMethod]
    [DynamicData(nameof(Forks))]
    public void ANumberedStackFoldsAndIsAdoptedWithoutTouchingTheCode(string name)
    {
        var fork = DogfoodFork.Load(name);
        if (fork.Numbered is not { } numbered)
        {
            Assert.Inconclusive($"{name} never had a numbered stack.");
            return;
        }

        var repo = DogfoodFork.At(fork, numbered.Head);
        var authors = repo.Authors().Where(entry => !entry.Key.StartsWith("fixup! ", StringComparison.Ordinal))
            .Select(entry => entry.Value).Order(StringComparer.Ordinal).ToArray();
        Assert.AreEqual(numbered.Changes + numbered.Fixups, repo.Subjects().Length);

        var fold = repo.Oxbow(["fold", "--plain", "--repo", repo.Directory, "--onto", fork.Base, .. repo.MergeOptions]);

        Assert.AreEqual(0, fold.ExitCode, fold.ToString());
        Assert.AreEqual(repo.Tree(numbered.Head), repo.Tree("HEAD"), "a fold keeps the final tree");
        Assert.HasCount(numbered.Changes, repo.Subjects());
        Assert.IsFalse(repo.Subjects().Any(subject => subject.StartsWith("fixup! ", StringComparison.Ordinal)));
        var folded = repo.Head;

        var adopt = repo.Oxbow([
            "adopt-records", "--plain", "--repo", repo.Directory, "--upstream", fork.Base,
            "--from-prefix", fork.Prefix, "--from-dir", numbered.FromDir,
            "--map", Path.Combine(DogfoodFork.FixtureDirectory(name), "map.tsv")]);

        Assert.AreEqual(0, adopt.ExitCode, adopt.ToString());
        Assert.IsEmpty(
            repo.Git("diff", "--name-only", folded, "HEAD", "--", ".", $":!{numbered.FromDir}", ":!changes"),
            "adoption moves the records and nothing else");
        Assert.IsEmpty(repo.Lines("ls-tree", "--name-only", "HEAD", numbered.FromDir + "/"));
        Assert.HasCount(numbered.Changes, repo.Lines("ls-tree", "--name-only", "HEAD", "changes/"));
        CollectionAssert.AreEqual(authors, repo.Authors().Values.Order(StringComparer.Ordinal).ToArray(), "every change keeps its author and date");

        // What is left is the order, which the records' dependencies decide.
        var check = repo.Oxbow(["check", "--json", .. repo.StackOptions]);
        using var json = JsonDocument.Parse(check.Output);
        var problems = json.RootElement.GetProperty("findings").EnumerateArray()
            .Where(finding => finding.GetProperty("severity").GetString() == "problem")
            .Select(finding => finding.GetProperty("code").GetString())
            .Distinct()
            .ToArray();
        CollectionAssert.IsSubsetOf(problems, new[] { "out-of-order" }, check.Output);
    }

    /// <summary>What every rewrite keeps: the tree, the authors and their dates, a backup of where it started, a clean tree.</summary>
    private static void AssertRewriteKept(DogfoodRepository repo, string before, Dictionary<string, string> authors)
    {
        Assert.AreEqual(repo.Tree(before), repo.Tree("HEAD"), "a rewrite keeps the final tree");
        CollectionAssert.AreEquivalent(authors.ToArray(), repo.Authors().ToArray(), "a rewrite keeps who wrote each change, and when");
        CollectionAssert.Contains(repo.Lines("for-each-ref", "--format=%(objectname)", "refs/oxbow/backup/"), before, "the stack is backed up before it is rewritten");
        Assert.IsEmpty(repo.Git("status", "--porcelain"));
        Assert.IsFalse(Directory.Exists(Path.Combine(repo.Directory, ".git", "rebase-merge")));
    }

    private static List<JsonElement> Changes(OxbowRun status)
    {
        using var json = JsonDocument.Parse(status.Output);
        return [.. json.RootElement.GetProperty("changes").EnumerateArray().Select(change => change.Clone())];
    }

    /// <summary>
    /// Swaps neighbouring changes near the top that share no file and do not depend on each other, so the stack's
    /// result is the same and only its order is wrong. Returns how many pairs it swapped.
    /// </summary>
    private static int SwapIndependentNeighbours(DogfoodRepository repo, int window, int pairs)
    {
        var changes = Changes(repo.Oxbow(["status", "--json", .. repo.StackOptions]));
        var top = changes.Skip(Math.Max(0, changes.Count - window)).ToList();
        var order = top.Select(change => change.GetProperty("commit").GetString()!).ToList();
        var swapped = 0;
        for (var i = top.Count - 1; i > 0 && swapped < pairs; i--)
        {
            var (lower, upper) = (top[i - 1], top[i]);
            var shared = Strings(lower, "files").Intersect(Strings(upper, "files"), StringComparer.Ordinal).Any();
            var depends = Strings(upper, "depends_on").Contains(lower.GetProperty("slug").GetString()!, StringComparer.Ordinal);
            if (shared || depends)
            {
                continue;
            }

            (order[i - 1], order[i]) = (order[i], order[i - 1]);
            swapped++;
            i--; // a change moves once
        }

        repo.Git("reset", "--quiet", "--hard", order.Count == changes.Count ? repo.Fork.Base : changes[changes.Count - top.Count - 1].GetProperty("commit").GetString()!);
        foreach (var commit in order)
        {
            repo.Git("cherry-pick", "--allow-empty", commit);
        }

        return swapped;
    }

    private static string[] Strings(JsonElement change, string property) =>
        [.. change.GetProperty(property).EnumerateArray().Select(item => item.GetString()!)];
}
