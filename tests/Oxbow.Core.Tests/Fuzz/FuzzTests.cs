using System.Globalization;
using System.Text.RegularExpressions;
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
/// failure names the seed and the iteration, and writes the input under <c>OXBOW_FUZZ_CRASHES</c> when that is set:
/// a line for each text the target takes, escaped so that every character survives.
/// </remarks>
[TestClass]
public sealed class FuzzTests
{
    private static readonly HashSet<string> Sha = new(StringComparer.Ordinal) { "sha256" };
    private static readonly Lazy<Corpus> Seeds = new(Corpus.FromFixture);

    /// <summary>The targets: a name, the corpus it mutates, how many texts it takes, and what must hold for any text at all.</summary>
    private static readonly Dictionary<string, (Func<Corpus, IReadOnlyList<string>> Corpus, int Texts, Action<IReadOnlyList<string>> Run)> All = new(StringComparer.Ordinal)
    {
        ["record"] = (corpus => corpus.Records, 1, One(text =>
        {
            var (record, problems) = ChangeRecord.Parse("changes/a_b_c.md", text);
            Assert.IsTrue(record is not null || problems.Count > 0, "a record is read, or something is said about it");
        }
        )),
        ["frontmatter"] = (corpus => corpus.Records, 1, One(text => Assert.IsNotNull(FlatFrontmatterReader.Instance.Read(text)))),
        ["keyed-merge"] = (corpus => corpus.Manifests, 3, texts =>
        {
            var result = KeyedLinesMerge.Merge(texts[0], texts[1], texts[2], Sha);
            if (result.Merged is { } merged)
            {
                Assert.AreEqual(merged, KeyedLinesMerge.Merge(merged, merged, merged, Sha).Merged, "what a clean merge writes, it can read");
            }
        }
        ),
        ["merge-rule"] = (corpus => corpus.Rules, 1, One(text => Assert.IsNotNull(MergeRule.Parse(text)))),
        ["adoption-map"] = (corpus => corpus.Maps, 1, One(text =>
        {
            var (map, problems) = AdoptionMap.Parse(text);
            Assert.AreEqual(map is null, problems.Count > 0, "a map is read, or its problems are listed, never both");
        }
        )),
        ["subject"] = (corpus => corpus.Messages, 1, One(text =>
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
        )),
        ["record-conversion"] = (corpus => corpus.NumberedRecords, 1, One(text =>
        {
            var map = AdoptionMap.Parse(FixtureProject.Map).Map!;
            Assert.IsNotNull(RecordConversion.Convert("docs/changes/0002-count-empty-lines.md", text, map.Find(2)!, map).Text);
        }
        )),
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
        var (corpus, texts, run) = All[target];
        var mutator = new Mutator(new Random(unchecked((seed * 397) + target.Sum(c => c))), corpus(Seeds.Value));
        foreach (var text in corpus(Seeds.Value))
        {
            Hold(target, [text, .. More(texts - 1)], run, "the corpus itself");
        }

        for (var iteration = 0; iteration < iterations; iteration++)
        {
            Hold(target, More(texts), run, $"OXBOW_FUZZ_SEED={seed}, iteration {iteration}");
        }

        string[] More(int count) => [.. Enumerable.Range(0, count).Select(_ => mutator.Next())];
    }

    [TestMethod]
    public void EveryRegressionStillHolds()
    {
        var root = Path.Combine(AppContext.BaseDirectory, "Fuzz", "Regressions");
        foreach (var directory in Directory.EnumerateDirectories(root))
        {
            var target = Path.GetFileName(directory);
            Assert.IsTrue(All.ContainsKey(target), $"Fuzz/Regressions/{target} names no fuzz target");
            foreach (var file in Directory.EnumerateFiles(directory).Order(StringComparer.Ordinal))
            {
                var texts = Load(file);
                Assert.HasCount(All[target].Texts, texts, $"{file} has a line for each text {target} takes");
                Hold(target, texts, All[target].Run, Path.GetFileName(file));
            }
        }
    }

    [TestMethod]
    public void ASavedInputLoadsAsItWas()
    {
        string[] texts = ["", "a\r\nb\\u0041 \"é\" \u2028", "half a pair: \uD800"];
        var file = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        try
        {
            Save(file, texts);
            CollectionAssert.AreEqual(texts, Load(file));
        }
        finally
        {
            File.Delete(file);
        }
    }

    private static Action<IReadOnlyList<string>> One(Action<string> run) => texts => run(texts[0]);

    // A line for each text, escaped: half a surrogate pair cannot be written as UTF-8, and a line ending must be kept.
    private static void Save(string file, IReadOnlyList<string> texts) => File.WriteAllLines(file, texts.Select(Escape));

    private static string[] Load(string file) => [.. File.ReadAllLines(file).Select(Regex.Unescape)];

    private static void Hold(string target, IReadOnlyList<string> texts, Action<IReadOnlyList<string>> run, string where)
    {
        try
        {
            run(texts);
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
            var escaped = texts.Select(Escape).ToList();
            if (Environment.GetEnvironmentVariable("OXBOW_FUZZ_CRASHES") is { Length: > 0 } crashes)
            {
                var hash = System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(string.Join('\n', escaped)));
                var file = Path.Combine(crashes, target, Convert.ToHexString(hash)[..16] + ".txt");
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(file)!);
                    Save(file, texts);
                    saved = $"\nThe input is in {file}.";
                }
                catch (Exception unsaved) when (unsaved is IOException or UnauthorizedAccessException)
                {
                    // What broke matters more than where it is kept.
                    saved = $"\nThe input could not be saved: {unsaved.Message}";
                }
            }

            var shown = string.Join("\n", escaped.Select(text => text.Length > 1000 ? text[..1000] + "..." : text));
            Assert.Fail($"{target} broke on an input ({where}): {e.GetType().Name}: {e.Message}{saved}\nThe input, escaped, a line for each text:\n{shown}");
        }
    }

    private static string Escape(string text) =>
        string.Concat(text.Select(c => c is >= ' ' and < (char)127 and not '\\' ? c.ToString() : c == '\n' ? "\\n" : $"\\u{(int)c:x4}"));

    private static int Setting(string name, int otherwise) =>
        long.TryParse(Environment.GetEnvironmentVariable(name), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
            ? unchecked((int)value) // A CI run's id, which the scheduled seed is, is longer than an int.
            : otherwise;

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
