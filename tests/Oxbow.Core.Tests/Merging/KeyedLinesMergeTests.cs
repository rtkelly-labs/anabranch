using Oxbow.Core.Merging;

namespace Oxbow.Core.Tests.Merging;

[TestClass]
public sealed class KeyedLinesMergeTests
{
    private static readonly HashSet<string> Sha = new(["sha256"], StringComparer.Ordinal);

    private static string Manifest(params string[] entries) =>
        "[\n" + string.Join(",\n", entries.Select(e => "  " + e)) + "\n]\n";

    private static string E(string member, string sha) =>
        $"{{\"file\": \"A.cs\", \"member\": \"{member}\", \"sha256\": \"{sha}\"}}";

    [TestMethod]
    public void ARehashBesideAnAddedEntryMergesCleanly()
    {
        // The fixup rehashes M1; the later change adds M2 right after it. A line merge conflicts here.
        var ancestor = Manifest(E("M1", "old"));
        var ours = Manifest(E("M1", "new"));
        var theirs = Manifest(E("M1", "old"), E("M2", "two"));

        var result = KeyedLinesMerge.Merge(ancestor, ours, theirs, Sha);

        Assert.AreEqual(Manifest(E("M1", "new"), E("M2", "two")), result.Merged);
    }

    [TestMethod]
    public void TheSameChangeOnBothSidesIsTakenOnce()
    {
        var ancestor = Manifest(E("M1", "old"));
        var both = Manifest(E("M1", "new"));

        Assert.AreEqual(both, KeyedLinesMerge.Merge(ancestor, both, both, Sha).Merged);
    }

    [TestMethod]
    public void DifferentValuesForTheSameEntryConflict()
    {
        var result = KeyedLinesMerge.Merge(Manifest(E("M1", "old")), Manifest(E("M1", "a")), Manifest(E("M1", "b")), Sha);

        Assert.IsNull(result.Merged);
        Assert.HasCount(1, result.Conflicts);
        Assert.Contains("M1", result.Conflicts[0]);
    }

    [TestMethod]
    public void RemovedOnOneSideAndChangedOnTheOtherConflicts()
    {
        var result = KeyedLinesMerge.Merge(
            Manifest(E("M1", "old"), E("M2", "x")), Manifest(E("M2", "x")), Manifest(E("M1", "new"), E("M2", "x")), Sha);

        Assert.IsNull(result.Merged);
        Assert.HasCount(1, result.Conflicts);
    }

    [TestMethod]
    public void AnEntryRemovedByTheirsIsRemoved()
    {
        var result = KeyedLinesMerge.Merge(
            Manifest(E("M1", "x"), E("M2", "y")), Manifest(E("M1", "x"), E("M2", "y")), Manifest(E("M2", "y")), Sha);

        Assert.AreEqual(Manifest(E("M2", "y")), result.Merged);
    }

    [TestMethod]
    public void OnlyTheChangedFieldIsReplaced()
    {
        // Ours reformats nothing but changes sha256; theirs changes another value field. Both land, and ours'
        // spacing is kept.
        var fields = new HashSet<string>(["sha256", "note"], StringComparer.Ordinal);
        var ancestor = Manifest("{\"member\": \"M1\", \"note\": \"a\", \"sha256\": \"old\"}");
        var ours = Manifest("{\"member\": \"M1\",  \"note\": \"a\", \"sha256\": \"new\"}");
        var theirs = Manifest("{\"member\": \"M1\", \"note\": \"b\", \"sha256\": \"old\"}");

        var result = KeyedLinesMerge.Merge(ancestor, ours, theirs, fields);

        Assert.AreEqual(Manifest("{\"member\": \"M1\",  \"note\": \"b\", \"sha256\": \"new\"}"), result.Merged);
    }

    [TestMethod]
    public void CrlfAndTheIndentAreKept()
    {
        static string Crlf(string text) => text.Replace("\n", "\r\n", StringComparison.Ordinal);
        var result = KeyedLinesMerge.Merge(
            Crlf(Manifest(E("M1", "old"))), Crlf(Manifest(E("M1", "new"))), Crlf(Manifest(E("M1", "old"), E("M2", "two"))), Sha);

        Assert.AreEqual(Crlf(Manifest(E("M1", "new"), E("M2", "two"))), result.Merged);
    }

    [TestMethod]
    public void AFileNotOneEntryPerLineIsDeclined()
    {
        var pretty = "[\n  {\n    \"member\": \"M1\"\n  }\n]\n";

        var result = KeyedLinesMerge.Merge(pretty, pretty, pretty, Sha);

        Assert.IsNull(result.Merged);
        Assert.IsNotNull(result.NotKeyed);
    }

    [TestMethod]
    public void DuplicateKeysConflict()
    {
        var result = KeyedLinesMerge.Merge(
            Manifest(E("M1", "x")), Manifest(E("M1", "x")), Manifest(E("M1", "x"), E("M1", "y")), Sha);

        Assert.IsNull(result.Merged);
        Assert.IsNotEmpty(result.Conflicts);
    }

    [TestMethod]
    public void AFieldNameThatSpellsTwoFieldsIsNotThoseTwo()
    {
        var two = "{\"a\": 1, \"b\": 2, \"sha256\": \"old\"}";
        var one = "{\"a\\\": 1, \\\"b\": 2, \"sha256\": \"old\"}";

        var result = KeyedLinesMerge.Merge(Manifest(two), Manifest(two.Replace("old", "new", StringComparison.Ordinal)), Manifest(one), Sha);

        Assert.IsNull(result.Merged, "theirs replaced the entry ours changed");
        Assert.HasCount(1, result.Conflicts);
    }

    [TestMethod]
    public void AFieldNameThatIsNotTextIsDeclined()
    {
        var text = Manifest("{\"\\uDEAD\": 1}");

        Assert.IsNotNull(KeyedLinesMerge.Merge(text, text, text, Sha).NotKeyed);
    }

    [TestMethod]
    public void AnEmptyManifestMerges() =>
        Assert.AreEqual(Manifest(E("M1", "x")), KeyedLinesMerge.Merge("[\n]\n", "[\n]\n", Manifest(E("M1", "x")), Sha).Merged);
}
