using CsCheck;
using Oxbow.Core.Merging;

namespace Oxbow.Core.Tests.Properties;

/// <summary>The laws of the keyed merge, on manifests of up to eight members with one value field.</summary>
[TestClass]
public sealed class KeyedLinesMergeProperties
{
    private static readonly HashSet<string> Sha = new(["sha256"], StringComparer.Ordinal);

    /// <summary>A manifest: some of the members M0 to M7, each with one of three hashes, in member order.</summary>
    private static readonly Gen<SortedDictionary<int, int>> Manifest =
        Gen.Int[-1, 2].Array[8].Select(values =>
        {
            var entries = new SortedDictionary<int, int>();
            for (var member = 0; member < values.Length; member++)
            {
                if (values[member] >= 0)
                {
                    entries[member] = values[member];
                }
            }

            return entries;
        });

    private static string Text(SortedDictionary<int, int> entries) =>
        entries.Count == 0 ? "[\n]\n" : "[\n" + string.Join(",\n", entries.Select(e => $"  {{\"file\": \"A.cs\", \"member\": \"M{e.Key}\", \"sha256\": \"h{e.Value}\"}}")) + "\n]\n";

    [TestMethod]
    public void NothingChangedMergesToTheSameText() =>
        Manifest.Sample(a => Assert.AreEqual(Text(a), KeyedLinesMerge.Merge(Text(a), Text(a), Text(a), Sha).Merged));

    [TestMethod]
    public void AChangeOnOneSideOnlyIsTaken() =>
        Gen.Select(Manifest, Manifest).Sample((a, x) =>
        {
            Assert.AreEqual(Text(x), KeyedLinesMerge.Merge(Text(a), Text(x), Text(a), Sha).Merged, "ours changed, theirs did not");
            Assert.AreEqual(Text(x), KeyedLinesMerge.Merge(Text(a), Text(a), Text(x), Sha).Merged, "theirs changed, ours did not");
        });

    [TestMethod]
    public void TheSameChangeOnBothSidesIsTakenOnce() =>
        Gen.Select(Manifest, Manifest).Sample((a, x) =>
            Assert.AreEqual(Text(x), KeyedLinesMerge.Merge(Text(a), Text(x), Text(x), Sha).Merged));

    [TestMethod]
    public void AMergeIsCleanOrConflictsOrDeclinesAndSaysWhich() =>
        Gen.Select(Manifest, Manifest, Manifest).Sample((a, x, y) =>
        {
            var result = KeyedLinesMerge.Merge(Text(a), Text(x), Text(y), Sha);

            var outcomes = (result.Merged is not null ? 1 : 0) + (result.Conflicts.Count > 0 ? 1 : 0) + (result.NotKeyed is not null ? 1 : 0);
            Assert.AreEqual(1, outcomes, "exactly one of merged, conflicts and declined");
            Assert.IsNull(result.NotKeyed, "these manifests are all keyed");
        });

    [TestMethod]
    public void ACleanMergeHoldsEachSidesChangesAndNothingElse() =>
        Gen.Select(Manifest, Manifest, Manifest).Sample((a, x, y) =>
        {
            if (KeyedLinesMerge.Merge(Text(a), Text(x), Text(y), Sha).Merged is not { } merged)
            {
                return;
            }

            // Member by member, as a three-way merge decides it.
            var expected = new SortedDictionary<int, int>();
            for (var member = 0; member < 8; member++)
            {
                var (was, ours, theirs) = (Value(a, member), Value(x, member), Value(y, member));
                var value = ours == was ? theirs : ours;
                Assert.IsTrue(ours == was || theirs == was || ours == theirs, $"M{member} changed differently on both sides, yet the merge was clean");
                if (value is { } kept)
                {
                    expected[member] = kept;
                }
            }

            CollectionAssert.AreEquivalent(Lines(Text(expected)), Lines(merged));
            Assert.AreEqual(merged, KeyedLinesMerge.Merge(merged, merged, merged, Sha).Merged, "what it writes, it can read");
        });

    [TestMethod]
    public void AMemberChangedDifferentlyOnBothSidesConflicts() =>
        Gen.Select(Manifest, Manifest, Manifest).Sample((a, x, y) =>
        {
            var clash = Enumerable.Range(0, 8).Any(member =>
                Value(x, member) != Value(a, member) && Value(y, member) != Value(a, member) && Value(x, member) != Value(y, member));

            var result = KeyedLinesMerge.Merge(Text(a), Text(x), Text(y), Sha);

            Assert.AreEqual(clash, result.Conflicts.Count > 0, string.Join("; ", result.Conflicts));
        });

    [TestMethod]
    public void SwappingTheSidesMergesTheSameEntries() =>
        Gen.Select(Manifest, Manifest, Manifest).Sample((a, x, y) =>
        {
            var one = KeyedLinesMerge.Merge(Text(a), Text(x), Text(y), Sha);
            var other = KeyedLinesMerge.Merge(Text(a), Text(y), Text(x), Sha);

            Assert.AreEqual(one.Clean, other.Clean);
            if (one.Clean)
            {
                CollectionAssert.AreEquivalent(Lines(one.Merged!), Lines(other.Merged!));
            }
        });

    [TestMethod]
    public void AnyTextMergesOrDeclinesAndNeverThrows() =>
        Gen.Select(Generators.AnyText, Generators.AnyText, Generators.AnyText).Sample((a, x, y) =>
            Assert.IsNotNull(KeyedLinesMerge.Merge(a, x, y, Sha)));

    private static int? Value(SortedDictionary<int, int> entries, int member) =>
        entries.TryGetValue(member, out var value) ? value : null;

    private static List<string> Lines(string text) =>
        [.. text.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(line => line.TrimEnd(','))];
}
