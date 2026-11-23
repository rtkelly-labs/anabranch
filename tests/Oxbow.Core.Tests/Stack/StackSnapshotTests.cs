using Oxbow.Core.Stack;

namespace Oxbow.Core.Tests.Stack;

[TestClass]
public sealed class StackSnapshotTests
{
    [TestMethod]
    public void LoadsTheStackAboveTheBase()
    {
        var source = new FakeStackSource().Change("data_page_v2").Commit("fixup! fork(data_page_v2): data page v2", "src/a.cs");

        var snapshot = source.Load();

        Assert.AreEqual(source.HeadSha, snapshot.Head);
        Assert.AreEqual(FakeStackSource.UpstreamSha, snapshot.Upstream);
        Assert.AreEqual(FakeStackSource.BaseSha, snapshot.Base);
        Assert.HasCount(2, snapshot.Commits);
        Assert.AreEqual(new ChangeSubject("data_page_v2", "data page v2"), snapshot.SubjectOf(snapshot.Commits[0]));
        Assert.AreEqual(new FixupSubject("data_page_v2"), snapshot.SubjectOf(snapshot.Commits[1]));
        CollectionAssert.AreEqual(new[] { "data_page_v2" }, snapshot.Records.Keys.ToArray());
        Assert.IsEmpty(snapshot.RecordProblems);
    }

    [TestMethod]
    public void KeepsEachRecordProblem()
    {
        var source = new FakeStackSource();
        source.Files["changes/broken_record_here.md"] = "no frontmatter";

        var snapshot = source.Load();

        Assert.IsEmpty(snapshot.Records);
        Assert.IsNotEmpty(snapshot.RecordProblems);
        Assert.IsTrue(snapshot.RecordProblems.All(problem => problem.Path == "changes/broken_record_here.md"));
    }

    [TestMethod]
    public void ASecondRecordWithTheSameSlugIsAProblem()
    {
        var source = new FakeStackSource();
        source.Files["changes/a_a_a.md"] = FakeStackSource.RecordText("a_a_a");
        source.Files["changes/b_b_b.md"] = FakeStackSource.RecordText("a_a_a");

        var snapshot = source.Load();

        Assert.AreEqual("changes/a_a_a.md", snapshot.Records["a_a_a"].Path);
        Assert.AreEqual("changes/b_b_b.md: changes/a_a_a.md has the same slug", snapshot.RecordProblems.Single().ToString());
    }

    [TestMethod]
    [DataRow("changes/a_a_a.md", true)]
    [DataRow("changes/README.md", false)]
    [DataRow("changes/readme.md", false)]
    [DataRow("changes/notes.txt", false)]
    [DataRow("changes/deeper/a_a_a.md", false)]
    [DataRow("other/a_a_a.md", false)]
    public void KnowsWhichFilesAreRecords(string path, bool isRecord) =>
        Assert.AreEqual(isRecord, StackSnapshot.IsRecordPath("changes", path));

    [TestMethod]
    public void ReadsUpstreamsPathsOnlyWhenAsked()
    {
        var source = new FakeStackSource();
        source.UpstreamPaths.Add("src/upstream.cs");

        var snapshot = source.Load();

        Assert.IsFalse(snapshot.UpstreamPaths.IsValueCreated);
        Assert.Contains("src/upstream.cs", snapshot.UpstreamPaths.Value);
    }
}
