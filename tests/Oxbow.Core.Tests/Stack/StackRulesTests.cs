using Oxbow.Core.Stack;

namespace Oxbow.Core.Tests.Stack;

[TestClass]
public sealed class StackRulesTests
{
    [TestMethod]
    public void AStackOfRecordedChangesInOrderPasses()
    {
        var source = new FakeStackSource()
            .Change("fix_a_thing", files: "src/A.cs")
            .Change("fix_b_thing", dependsOn: ["fix_a_thing"], files: "src/B.cs");

        Assert.IsEmpty(StackRules.Check(source.Load()));
    }

    [TestMethod]
    public void AnEmptyStackPasses() =>
        Assert.IsEmpty(StackRules.Check(new FakeStackSource().Load()));

    [TestMethod]
    public void AMergeCommitIsAProblem()
    {
        var source = new FakeStackSource().Change("fix_a_thing");
        source.Merges.Add("m000000000000000");

        var finding = Single(source, FindingCode.MergeCommit);

        Assert.AreEqual("m000000000000000", finding.Commit);
        Assert.Contains("m000000000 is a merge commit", finding.Message);
    }

    [TestMethod]
    public void EachRecordProblemIsAFinding()
    {
        var source = new FakeStackSource().Commit("fork(fix_a_thing): fix a thing", "changes/fix_a_thing.md");
        source.Files["changes/fix_a_thing.md"] = "---\nslug: fix_a_thing\n---\n";

        var findings = StackRules.Check(source.Load());

        Assert.IsGreaterThanOrEqualTo(2, findings.Count(finding => finding.Code == FindingCode.RecordInvalid));
        Assert.IsTrue(findings.Where(finding => finding.Code == FindingCode.RecordInvalid).All(finding => finding.Slug == "fix_a_thing"));
        Assert.IsFalse(findings.Any(finding => finding.Code == FindingCode.NoRecord), "an invalid record is not also a missing one");
    }

    [TestMethod]
    public void ARecordNamedForAnotherSlugIsAProblem()
    {
        var source = new FakeStackSource().Commit("fork(fix_a_thing): fix a thing", "changes/a_thing_fixed.md");
        source.Files["changes/a_thing_fixed.md"] = FakeStackSource.RecordText("fix_a_thing");

        var findings = Codes(source);

        Assert.Contains(FindingCode.RecordName, findings);
        Assert.Contains(
            "changes/a_thing_fixed.md has slug fix_a_thing: name it changes/fix_a_thing.md",
            StackRules.Check(source.Load()).Select(finding => finding.Message));
    }

    [TestMethod]
    [DataRow("tweak a thing")]
    [DataRow("fork(0002): a number, not a slug")]
    [DataRow("other(fix_a_thing): another prefix")]
    public void ACommitThatIsNotAChangeIsAProblem(string subject)
    {
        var source = new FakeStackSource().Commit(subject, "src/A.cs");

        var finding = Single(source, FindingCode.NotAChange);

        Assert.AreEqual(source.HeadSha, finding.Commit);
        Assert.Contains($"'{subject}' is not a change", finding.Message);
    }

    [TestMethod]
    public void AFixupOfNoChangeIsAProblem()
    {
        var source = new FakeStackSource().Commit("fixup! fork(fix_a_thing): fix a thing", "src/A.cs");

        Assert.AreEqual("fix_a_thing", Single(source, FindingCode.FixupOrphan).Slug);
    }

    [TestMethod]
    public void APendingFixupIsANotice()
    {
        var source = new FakeStackSource().Change("fix_a_thing", files: "src/A.cs").Commit("fixup! fork(fix_a_thing): fix a thing", "src/A.cs");

        var findings = StackRules.Check(source.Load());

        var finding = findings.Single();
        Assert.AreEqual(FindingCode.FixupPending, finding.Code);
        Assert.IsFalse(finding.IsProblem);
    }

    [TestMethod]
    public void TwoCommitsForOneChangeAreAProblem()
    {
        var source = new FakeStackSource().Change("fix_a_thing", files: "src/A.cs").Commit("fork(fix_a_thing): again", "src/A.cs");

        var finding = Single(source, FindingCode.DuplicateChange);

        Assert.AreEqual(source.HeadSha, finding.Commit);
    }

    [TestMethod]
    public void AChangeWithoutARecordIsAProblem()
    {
        var source = new FakeStackSource().Commit("fork(fix_a_thing): fix a thing", "src/A.cs");

        Assert.Contains("has no record changes/fix_a_thing.md", Single(source, FindingCode.NoRecord).Message);
    }

    [TestMethod]
    public void ARecordAddedByAnotherCommitIsAProblem()
    {
        var source = new FakeStackSource()
            .Commit("fork(fix_a_thing): fix a thing", "src/A.cs")
            .Commit("fork(the_record_itself): the record", "changes/fix_a_thing.md", "changes/the_record_itself.md");
        source.Files["changes/fix_a_thing.md"] = FakeStackSource.RecordText("fix_a_thing");
        source.Files["changes/the_record_itself.md"] = FakeStackSource.RecordText("the_record_itself");

        Assert.AreEqual("fix_a_thing", Single(source, FindingCode.RecordNotInCommit).Slug);
    }

    [TestMethod]
    public void ARecordWithoutACommitIsAProblem()
    {
        var source = new FakeStackSource().Change("fix_a_thing");
        source.Files["changes/no_commit_yet.md"] = FakeStackSource.RecordText("no_commit_yet");

        Assert.AreEqual("no_commit_yet", Single(source, FindingCode.NoCommit).Slug);
    }

    [TestMethod]
    public void AnUnknownDependencyIsAProblem()
    {
        var source = new FakeStackSource().Change("fix_a_thing", dependsOn: ["not_in_stack"]);

        Assert.Contains("depends on not_in_stack", Single(source, FindingCode.UnknownDependency).Message);
    }

    [TestMethod]
    public void ACycleIsAProblemNamedAsAPath()
    {
        var source = new FakeStackSource()
            .Change("fix_a_thing", dependsOn: ["fix_b_thing"])
            .Change("fix_b_thing", dependsOn: ["fix_a_thing"]);

        Assert.Contains("fix_a_thing -> fix_b_thing -> fix_a_thing", Single(source, FindingCode.DependencyCycle).Message);
    }

    [TestMethod]
    public void ADependencyAboveItsChangeIsOutOfOrder()
    {
        var source = new FakeStackSource()
            .Change("fix_a_thing", dependsOn: ["fix_b_thing"])
            .Change("fix_b_thing");

        var finding = Single(source, FindingCode.OutOfOrder);

        Assert.AreEqual("fix_a_thing", finding.Slug);
        Assert.Contains("fork(fix_a_thing) is change 1, but the derived order puts fork(fix_b_thing) there: run `oxbow order`", finding.Message);
    }

    [TestMethod]
    public void IndependentChangesOutOfSlugOrderAreOutOfOrder()
    {
        var source = new FakeStackSource().Change("fix_b_thing").Change("fix_a_thing");

        Assert.AreEqual("fix_b_thing", Single(source, FindingCode.OutOfOrder).Slug);
    }

    [TestMethod]
    public void GroupDecidesBeforeSlug()
    {
        var source = new FakeStackSource().Change("fix_b_thing").Change("fix_a_thing", group: "net");

        Assert.IsEmpty(StackRules.Check(source.Load()));
    }

    [TestMethod]
    public void FixupsDoNotCountTowardsTheOrder()
    {
        var source = new FakeStackSource()
            .Change("fix_a_thing")
            .Change("fix_b_thing")
            .Commit("fixup! fork(fix_a_thing): fix a thing", "src/A.cs");

        CollectionAssert.AreEqual(new[] { FindingCode.FixupPending }, Codes(source));
    }

    [TestMethod]
    public void AnAdditionThatEditsUpstreamsFilesIsAProblem()
    {
        var source = new FakeStackSource().Change("add_the_docs", kind: "addition", files: ["docs/new.md", "src/A.cs"]);
        source.UpstreamPaths.Add("src/A.cs");

        Assert.Contains("changes upstream's files (src/A.cs)", Single(source, FindingCode.AdditionTouchesUpstream).Message);
    }

    [TestMethod]
    public void AnAdditionsFixupsCountToo()
    {
        var source = new FakeStackSource()
            .Change("add_the_docs", kind: "addition", files: "docs/new.md")
            .Commit("fixup! fork(add_the_docs): add the docs", "src/A.cs");
        source.UpstreamPaths.Add("src/A.cs");

        Single(source, FindingCode.AdditionTouchesUpstream);
    }

    [TestMethod]
    public void AnAdditionOfNewFilesPasses()
    {
        var source = new FakeStackSource().Change("add_the_docs", kind: "addition", files: "docs/new.md");
        source.UpstreamPaths.Add("src/A.cs");

        Assert.IsEmpty(StackRules.Check(source.Load()));
    }

    private static Finding Single(FakeStackSource source, string code)
    {
        var findings = StackRules.Check(source.Load());
        var matching = findings.Where(finding => finding.Code == code).ToList();
        Assert.HasCount(1, matching, string.Join("\n", findings));
        Assert.IsTrue(matching[0].IsProblem);
        return matching[0];
    }

    private static List<string> Codes(FakeStackSource source) =>
        [.. StackRules.Check(source.Load()).Select(finding => finding.Code)];
}
