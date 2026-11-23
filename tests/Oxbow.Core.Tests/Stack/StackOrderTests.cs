using Oxbow.Core.Records;
using Oxbow.Core.Stack;

namespace Oxbow.Core.Tests.Stack;

[TestClass]
public sealed class StackOrderTests
{
    [TestMethod]
    public void IndependentChangesGoBySlug() =>
        AssertOrder("a_a_a b_b_b c_c_c", Derive(R("c_c_c"), R("a_a_a"), R("b_b_b")));

    [TestMethod]
    public void GroupComesBeforeSlug() =>
        AssertOrder("z_z_z a_a_a y_y_y", Derive(R("a_a_a", "net"), R("y_y_y", "net"), R("z_z_z")));

    [TestMethod]
    public void AChangeComesAfterWhatItNeeds() =>
        AssertOrder("b_b_b a_a_a", Derive(R("a_a_a", needs: ["b_b_b"]), R("b_b_b")));

    [TestMethod]
    public void ADependencyOutranksGroup() =>
        AssertOrder("b_b_b a_a_a", Derive(R("a_a_a", needs: ["b_b_b"]), R("b_b_b", "z")));

    [TestMethod]
    public void ADiamondSettlesByGroupThenSlug() =>
        AssertOrder(
            "top_top_top left_left_left right_right_right bottom_bottom_bottom",
            Derive(
                R("bottom_bottom_bottom", needs: ["left_left_left", "right_right_right"]),
                R("right_right_right", needs: ["top_top_top"]),
                R("left_left_left", needs: ["top_top_top"]),
                R("top_top_top")));

    [TestMethod]
    public void AReadyChangeWaitsForNothingItDoesNotNeed() =>
        AssertOrder("a_a_a b_b_b c_c_c", Derive(R("c_c_c", needs: ["a_a_a"]), R("b_b_b"), R("a_a_a")));

    [TestMethod]
    public void UnknownDependenciesAreLeftToTheRules() =>
        AssertOrder("a_a_a", Derive(R("a_a_a", needs: ["not_in_stack"])));

    [TestMethod]
    public void ShuffledInputGivesTheSameOrder()
    {
        ChangeRecord[] records =
        [
            R("e_e_e", "g2", ["c_c_c"]), R("d_d_d", "g1"), R("c_c_c", needs: ["a_a_a"]),
            R("b_b_b", "g1", ["a_a_a"]), R("a_a_a"), R("f_f_f", "g2"),
        ];
        var expected = string.Join(' ', StackOrder.Derive(records).Slugs);

        for (var i = 0; i < records.Length; i++)
        {
            ChangeRecord[] rotated = [.. records[i..], .. records[..i]];
            AssertOrder(expected, StackOrder.Derive(rotated));
            AssertOrder(expected, StackOrder.Derive(rotated.Reverse()));
        }
    }

    [TestMethod]
    public void ACycleOfOneIsNamed() =>
        AssertCycles("a_a_a -> a_a_a", Derive(R("a_a_a", needs: ["a_a_a"])));

    [TestMethod]
    public void ACycleOfTwoIsNamedFromItsLowestSlug() =>
        AssertCycles("a_a_a -> b_b_b -> a_a_a", Derive(R("b_b_b", needs: ["a_a_a"]), R("a_a_a", needs: ["b_b_b"])));

    [TestMethod]
    public void ACycleOfThreeIsNamedInPathOrder() =>
        AssertCycles(
            "a_a_a -> c_c_c -> b_b_b -> a_a_a",
            Derive(R("a_a_a", needs: ["c_c_c"]), R("b_b_b", needs: ["a_a_a"]), R("c_c_c", needs: ["b_b_b"])));

    [TestMethod]
    public void ChangesOutsideACycleAreStillOrdered()
    {
        var result = Derive(
            R("free_free_free"),
            R("x_x_x", needs: ["y_y_y"]),
            R("y_y_y", needs: ["x_x_x"]),
            R("above_the_cycle", needs: ["x_x_x"]));

        AssertOrder("free_free_free", result);
        AssertCycles("x_x_x -> y_y_y -> x_x_x", result);
    }

    [TestMethod]
    public void TwoCyclesAreBothNamed() =>
        AssertCycles(
            "a_a_a -> b_b_b -> a_a_a | c_c_c -> d_d_d -> c_c_c",
            Derive(R("a_a_a", needs: ["b_b_b"]), R("b_b_b", needs: ["a_a_a"]), R("c_c_c", needs: ["d_d_d"]), R("d_d_d", needs: ["c_c_c"])));

    [TestMethod]
    public void NumbersArePositions()
    {
        var result = Derive(R("b_b_b"), R("a_a_a"));

        Assert.AreEqual(1, result.NumberOf("a_a_a"));
        Assert.AreEqual(2, result.NumberOf("b_b_b"));
        Assert.AreEqual(0, result.NumberOf("not_in_stack"));
    }

    private static ChangeRecord R(string slug, string? group = null, string[]? needs = null) =>
        new(slug, $"changes/{slug}.md", slug, ChangeKind.Code, ChangeStatus.ForkOnly, needs ?? [], Group: group);

    private static StackOrderResult Derive(params ChangeRecord[] records) => StackOrder.Derive(records);

    private static void AssertOrder(string expected, StackOrderResult result) =>
        Assert.AreEqual(expected, string.Join(' ', result.Slugs));

    private static void AssertCycles(string expected, StackOrderResult result) =>
        Assert.AreEqual(expected, string.Join(" | ", result.Cycles.Select(cycle => string.Join(" -> ", cycle))));
}
