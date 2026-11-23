using Oxbow.Core.Ordering;
using Oxbow.Core.Stack;
using Oxbow.Core.Tests.Stack;

namespace Oxbow.Core.Tests.Ordering;

[TestClass]
public sealed class OrderPlanTests
{
    [TestMethod]
    public void ChangesOutOfOrderArePickedInTheDerivedOrder()
    {
        var source = new FakeStackSource()
            .Change("fix_c_thing", files: "src/C.cs")
            .Change("fix_b_thing", dependsOn: ["fix_c_thing"], files: "src/B.cs")
            .Change("fix_a_thing", files: "src/A.cs");

        var snapshot = source.Load();
        var plan = OrderPlan.For(snapshot);

        Assert.IsEmpty(plan.Blocking);
        Assert.IsFalse(plan.InOrder);
        CollectionAssert.AreEqual(
            new[] { "fork(fix_a_thing): fix a thing", "fork(fix_c_thing): fix c thing", "fork(fix_b_thing): fix b thing" },
            plan.Picks.Select(commit => commit.Subject).ToArray());
        CollectionAssert.AreEqual(new[] { "fix_a_thing", "fix_c_thing", "fix_b_thing" }, plan.Moved(snapshot).ToArray());
    }

    [TestMethod]
    public void ChangesInOrderNeedNoPicks()
    {
        var source = new FakeStackSource()
            .Change("fix_a_thing", files: "src/A.cs")
            .Change("fix_b_thing", files: "src/B.cs");

        var plan = OrderPlan.For(source.Load());

        Assert.IsTrue(plan.InOrder);
        Assert.IsEmpty(plan.Picks);
    }

    [TestMethod]
    public void APendingFixupBlocks()
    {
        var source = new FakeStackSource()
            .Change("fix_b_thing", files: "src/B.cs")
            .Change("fix_a_thing", files: "src/A.cs")
            .Commit("fixup! fork(fix_b_thing): fix b thing", "src/B.cs");

        var plan = OrderPlan.For(source.Load());

        Assert.AreEqual(FindingCode.FixupPending, plan.Blocking.Single().Code);
        Assert.IsEmpty(plan.Picks);
    }

    [TestMethod]
    public void AnyOtherProblemBlocks()
    {
        var source = new FakeStackSource()
            .Change("fix_b_thing", files: "src/B.cs")
            .Change("fix_a_thing", files: "src/A.cs")
            .Commit("tweak a thing", "src/A.cs");

        var plan = OrderPlan.For(source.Load());

        Assert.AreEqual(FindingCode.NotAChange, plan.Blocking.Single().Code);
        Assert.IsEmpty(plan.Picks);
    }

    [TestMethod]
    public void TheBackupIsNamedByUtcTime() =>
        Assert.AreEqual(
            "refs/oxbow/backup/20261123T063005Z",
            Order.BackupRef(new DateTimeOffset(2026, 11, 23, 7, 30, 5, TimeSpan.FromHours(1))));
}
