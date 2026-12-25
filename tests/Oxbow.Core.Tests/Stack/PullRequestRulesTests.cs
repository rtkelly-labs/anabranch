using Oxbow.Core.Stack;

namespace Oxbow.Core.Tests.Stack;

[TestClass]
public sealed class PullRequestRulesTests
{
    private static readonly StackSettings Settings = new("upstream", "fork");

    private static string Record(string slug) => $"---\nslug: {slug}\ntitle: \"A title\"\nstatus: fork-only\nkind: code\n---\n";

    private static string[] Codes(string title, string[] changed, params (string Path, string Text)[] files)
    {
        var head = files.ToDictionary(file => file.Path, file => file.Text, StringComparer.Ordinal);
        return [.. PullRequestRules.Check(Settings, title, changed, head.GetValueOrDefault).Select(finding => finding.Code)];
    }

    [TestMethod]
    public void AChangeWithItsRecordPasses() =>
        Assert.IsEmpty(Codes("fork(fix_a_thing): Fix it", ["changes/fix_a_thing.md", "src/a.cs"], ("changes/fix_a_thing.md", Record("fix_a_thing"))));

    [TestMethod]
    public void ASquashMergeNumberInTheTitleIsPartOfTheTitle() =>
        Assert.IsEmpty(Codes("fork(fix_a_thing): Fix it (#12)", ["changes/fix_a_thing.md"], ("changes/fix_a_thing.md", Record("fix_a_thing"))));

    [TestMethod]
    [DataRow("Fix it")]
    [DataRow("feat: fix it")]
    [DataRow("fork(0001): Fix it")]
    [DataRow("lake(fix_a_thing): Fix it")]
    [DataRow("fork(fix_a_thing):")]
    public void ATitleThatNamesNoChangeFails(string title) =>
        CollectionAssert.AreEqual(new[] { FindingCode.NotAChange }, Codes(title, []));

    [TestMethod]
    public void AChangeWithoutARecordFails() =>
        CollectionAssert.AreEqual(new[] { FindingCode.NoRecord }, Codes("fork(fix_a_thing): Fix it", ["src/a.cs"]));

    [TestMethod]
    public void AChangeWhoseRecordThePullRequestLeavesAloneFails() =>
        CollectionAssert.AreEqual(
            new[] { FindingCode.RecordNotInCommit },
            Codes("fork(fix_a_thing): Fix it", ["src/a.cs"], ("changes/fix_a_thing.md", Record("fix_a_thing"))));

    [TestMethod]
    public void ARecordThatDoesNotParseFails() =>
        CollectionAssert.Contains(
            Codes("fork(fix_a_thing): Fix it", ["changes/fix_a_thing.md"], ("changes/fix_a_thing.md", "---\nslug: fix_a_thing\n---\n")),
            FindingCode.RecordInvalid);

    [TestMethod]
    public void ARecordWithAnotherSlugFails() =>
        CollectionAssert.AreEqual(
            new[] { FindingCode.RecordName },
            Codes("fork(fix_a_thing): Fix it", ["changes/fix_a_thing.md"], ("changes/fix_a_thing.md", Record("fix_b_thing"))));

    [TestMethod]
    [DataRow("fixup! fork(fix_a_thing): Fix it")]
    [DataRow("squash! fork(fix_a_thing): Fix it")]
    [DataRow("amend! fork(fix_a_thing): Fix it")]
    public void AFixupOfARecordedChangePassesWithoutTouchingItsRecord(string title) =>
        Assert.IsEmpty(Codes(title, ["src/a.cs"], ("changes/fix_a_thing.md", Record("fix_a_thing"))));

    [TestMethod]
    public void AFixupOfAChangeWithNoRecordFails() =>
        CollectionAssert.AreEqual(new[] { FindingCode.FixupOrphan }, Codes("fixup! fork(fix_a_thing): Fix it", ["src/a.cs"]));

    [TestMethod]
    public void AFixupThatBreaksItsChangesRecordFails()
    {
        string Only(string text) => Codes("fixup! fork(fix_a_thing): Fix it", ["changes/fix_a_thing.md"], ("changes/fix_a_thing.md", text)).Distinct().Single();

        Assert.AreEqual(FindingCode.RecordInvalid, Only("no frontmatter"));
        Assert.AreEqual(FindingCode.RecordName, Only(Record("fix_b_thing")));
    }
}
