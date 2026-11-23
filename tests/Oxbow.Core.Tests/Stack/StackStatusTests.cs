using Oxbow.Core.Stack;

namespace Oxbow.Core.Tests.Stack;

[TestClass]
public sealed class StackStatusTests
{
    [TestMethod]
    public void ARowForEachChangeInCommitOrder()
    {
        var source = new FakeStackSource().Change("fix_b_thing").Change("fix_a_thing");

        var rows = StackStatus.Rows(source.Load());

        CollectionAssert.AreEqual(new[] { "fix_b_thing", "fix_a_thing" }, rows.Select(row => row.Slug).ToArray());
        CollectionAssert.AreEqual(new[] { 2, 1 }, rows.Select(row => row.Number).ToArray(), "numbers are places in the derived order");
    }

    [TestMethod]
    public void FixupsGoUnderTheirChange()
    {
        var source = new FakeStackSource()
            .Change("fix_a_thing")
            .Change("fix_b_thing")
            .Commit("fixup! fork(fix_a_thing): fix a thing", "src/A.cs")
            .Commit("squash! fork(fix_a_thing): fix a thing", "src/A.cs");

        var rows = StackStatus.Rows(source.Load());

        Assert.HasCount(2, rows[0].Fixups);
        Assert.IsEmpty(rows[1].Fixups);
    }

    [TestMethod]
    public void AChangeWithoutARecordHasNoNumber()
    {
        var source = new FakeStackSource().Commit("fork(fix_a_thing): fix a thing", "src/A.cs");

        var row = StackStatus.Rows(source.Load()).Single();

        Assert.IsNull(row.Record);
        Assert.AreEqual(0, row.Number);
    }

    [TestMethod]
    public void ASecondCommitForAChangeIsNotASecondRow()
    {
        var source = new FakeStackSource().Change("fix_a_thing").Commit("fork(fix_a_thing): again", "src/A.cs");

        Assert.HasCount(1, StackStatus.Rows(source.Load()));
    }

    [TestMethod]
    public void CommitsThatAreNotChangesHaveNoRow()
    {
        var source = new FakeStackSource().Commit("tweak a thing", "src/A.cs");

        Assert.IsEmpty(StackStatus.Rows(source.Load()));
    }
}
