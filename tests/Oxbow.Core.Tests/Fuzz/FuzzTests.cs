using System.Globalization;
using Oxbow.Core.Adoption;
using Oxbow.Core.Folding;
using Oxbow.Core.Git;
using Oxbow.Core.Merging;
using Oxbow.Core.Records;
using Oxbow.Core.Stack;
using Oxbow.Fixture;

namespace Oxbow.Core.Tests.Fuzz;

/// <summary>
/// Fuzzing of everything in Oxbow that reads text somebody else wrote: records, manifests, merge rules, adoption
/// maps and commit messages. The corpus is the fixture project's own files (<see cref="FixtureProject"/>); each
/// input is one of them, mutated. A target may refuse an input, with <see cref="OxbowException"/> or <see cref="FormatException"/>, which the
/// commands report; it must never throw anything else, and must
/// keep the few promises written beside it.
/// </summary>
/// <remarks>
/// <c>OXBOW_FUZZ_ITERATIONS</c> is how many inputs each target gets (3000 unless set), <c>OXBOW_FUZZ_SEED</c> the
/// seed (1 unless set, so a pull request's run is repeatable; the scheduled run takes a new seed each time). A
/// failure names the seed and the iteration, and writes the input under <c>OXBOW_FUZZ_CRASHES</c> when that is set.
/// </remarks>
[TestClass]
public sealed class FuzzTests
{
    private static readonly HashSet<string> Sha = new(StringComparer.Ordinal) { "sha256" };
    private static readonly Lazy<Corpus> Seeds = new(Corpus.FromFixture);

    /// <summary>The targets: a name, the corpus it mutates, and what must hold for any text at all.</summary>
    private static readonly Dictionary<string, (Func<Corpus, IReadOnlyList<string>> Corpus, Action<string, Mutator> Run)> All = new(StringComparer.Ordinal)
    {
        ["record"] = (corpus => corpus.Records, (text, mutator) =>
        {
            var (record, problems) = ChangeRecord.Parse("changes/a_b_c.md", text);
            Assert.IsTrue(record is not null || problems.Count > 0, "a record is read, or something is said about it");
        }
        ),
        ["frontmatter"] = (corpus => corpus.Records, (text, mutator) => Assert.IsNotNull(FlatFrontmatterReader.Instance.Read(text))),
        ["keyed-merge"] = (corpus => corpus.Manifests, (text, mutator) =>
        {
            var result = KeyedLinesMerge.Merge(text, mutator.Next(), mutator.Next(), Sha);
            if (result.Merged is { } merged)
            {
                Assert.AreEqual(merged, KeyedLinesMerge.Merge(merged, merged, merged, Sha).Merged, "what a clean merge writes, it can read");
            }
        }
        ),
        ["merge-rule"] = (corpus => corpus.Rules, (text, mutator) => Assert.IsNotNull(MergeRule.Parse(text))),
        ["adoption-map"] = (corpus => corpus.Maps, (text, mutator) =>
        {
            var (map, problems) = AdoptionMap.Parse(text);
            Assert.AreEqual(map is null, problems.Count > 0, "a map is read, or its problems are listed, never both");
        }
        ),
        ["subject"] = (corpus => corpus.Messages, (text, mutator) =>
        {
            Assert.IsNotNull(Subject.Parse(FixtureProject.Prefix, text));
            Assert.IsNotNull(FoldPlan.WithoutPullRequest(text));
            Assert.IsNotNull(FoldPlan.IsFixup(text).ToString());
            var map = AdoptionMap.Parse(FixtureProject.Map).Map!;
            var rewritten = SubjectRewrite.Rewrite(text, FixtureProject.Prefix, FixtureProject.Prefix, map);
            if (SubjectRewrite.NumberOf(FixtureProject.Prefix, text.Split('\n')[0]) is null)
            {
                Assert.AreEqual(text, rewritten, "a message that names no numbered change is left as it is");
            }
        }
        ),
        ["record-conversion"] = (corpus => corpus.NumberedRecords, (text, mutator) =>
        {
            var map = AdoptionMap.Parse(FixtureProject.Map).Map!;
            Assert.IsNotNull(RecordConversion.Convert("docs/changes/0002-count-empty-lines.md", text, map.Find(2)!, map).Text);
        }
        ),
    };

    [ClassCleanup]
    public static void Cleanup() => FixtureProject.DeleteShared();

    public static IEnumerable<object[]> Targets => All.Keys.Select(name => new object[] { name });

    [TestMethod]
    [DynamicData(nameof(Targets))]
    public void NoInputBreaksIt(string target)
    {
        var seed = Setting("OXBOW_FUZZ_SEED", 1);
        var iterations = Setting("OXBOW_FUZZ_ITERATIONS", 3000);
        var (corpus, run) = All[target];
        var mutator = new Mutator(new Random(unchecked((seed * 397) + target.Sum(c => c))), corpus(Seeds.Value));
        foreach (var text in corpus(Seeds.Value))
        {
            Hold(target, text, mutator, run, "the corpus itself");
        }

        for (var iteration = 0; iteration < iterations; iteration++)
        {
            Hold(target, mutator.Next(), mutator, run, $"OXBOW_FUZZ_SEED={seed}, iteration {iteration}");
        }
    }

    [TestMethod]
    public void EveryRegressionStillHolds()
    {
        var root = Path.Combine(AppContext.BaseDirectory, "Fuzz", "Regressions");
        foreach (var directory in Directory.EnumerateDirectories(root))
        {
            var target = Path.GetFileName(directory);
            Assert.IsTrue(All.ContainsKey(target), $"Fuzz/Regressions/{target} names no fuzz target");
            var corpus = All[target].Corpus(Seeds.Value);
            foreach (var file in Directory.EnumerateFiles(directory).Order(StringComparer.Ordinal))
            {
                Hold(target, File.ReadAllText(file), new Mutator(new Random(1), corpus), All[target].Run, Path.GetFileName(file));
            }
        }
    }

    private static void Hold(string target, string text, Mutator mutator, Action<string, Mutator> run, string where)
    {
        try
        {
            run(text, mutator);
        }
        catch (Exception e) when (e is OxbowException or FormatException)
        {
            // Saying no is allowed; falling over is not.
        }
#pragma warning disable CA1031 // Anything else a target throws is the finding.
        catch (Exception e)
#pragma warning restore CA1031
        {
            var saved = "";
            if (Environment.GetEnvironmentVariable("OXBOW_FUZZ_CRASHES") is { Length: > 0 } crashes)
            {
                Directory.CreateDirectory(Path.Combine(crashes, target));
                var file = Path.Combine(crashes, target, Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(text)))[..16] + ".txt");
                File.WriteAllText(file, text);
                saved = $"\nThe input is in {file}.";
            }

            Assert.Fail($"{target} broke on an input ({where}): {e.GetType().Name}: {e.Message}{saved}\nThe input, escaped:\n{Escape(text)}");
        }
    }

    private static string Escape(string text) =>
        string.Concat(text.Take(600).Select(c => c is >= ' ' and < (char)127 and not '\\' ? c.ToString() : c == '\n' ? "\\n\n" : $"\\u{(int)c:x4}"));

    private static int Setting(string name, int otherwise) =>
        int.TryParse(Environment.GetEnvironmentVariable(name), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ? value : otherwise;

    /// <summary>The fixture's own text, by kind: what the mutations start from.</summary>
    private sealed record Corpus(
        IReadOnlyList<string> Records,
        IReadOnlyList<string> NumberedRecords,
        IReadOnlyList<string> Manifests,
        IReadOnlyList<string> Messages,
        IReadOnlyList<string> Maps,
        IReadOnlyList<string> Rules)
    {
        public static Corpus FromFixture()
        {
            var git = new GitRepository(FixtureProject.Shared.Directory);
            string[] Files(string branch, string directory) =>
                [.. git.Run("ls-tree", "-r", "--name-only", branch, directory).Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(path => git.Run("show", $"{branch}:{path}"))];
            var branches = FixtureProject.Shared.Branches().Keys.ToList();
            return new Corpus(
                [.. branches.SelectMany(branch => Files(branch, "changes")).Distinct(StringComparer.Ordinal)],
                Files(FixtureProject.Numbered, "docs/changes"),
                [.. git.Run("log", "--format=%H", FixtureProject.Untidy, "--", FixtureProject.Manifest).Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(commit => git.Run("show", $"{commit}:{FixtureProject.Manifest}"))],
                [.. git.Run("log", "--all", "--format=%B%x00").Split('\0', StringSplitOptions.RemoveEmptyEntries).Select(message => message.Trim('\n')).Where(message => message.Length > 0).Distinct(StringComparer.Ordinal)],
                [FixtureProject.Map, "0001\tone_two_three\n", "1\tone_two_three\tA group\n"],
                [FixtureProject.MergeRule, "a/b.json=keyed-lines:values=sha256,size", "*.lock=keyed-lines"]);
        }
    }
}
