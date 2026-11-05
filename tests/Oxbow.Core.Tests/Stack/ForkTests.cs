using System.Collections.Immutable;
using Oxbow.Core.Stack;

namespace Oxbow.Core.Tests.Stack;

/// <summary>Example-based tests of the stack's rules: the baseline the property tests are measured against.</summary>
[TestClass]
public sealed class ForkTests
{
    static readonly Tree Upstream = Tree.Of([new("a.cs", "a0"), new("b.cs", "b0")]);

    static Change Make(string slug, string path, string? before, string? after, int wave = 1, string group = "g", string? dependsOn = null) =>
        new(slug, wave, group, dependsOn is null ? ImmutableArray<string>.Empty : [dependsOn], [new Edit(path, before, after)]);

    static void AssertOrder(Fork stack, params string[] expected) =>
        CollectionAssert.AreEqual(expected, stack.Order().ToArray());

    static void AssertRefused(StackResult result, RefusalKind kind, params string[] names)
    {
        Assert.IsNull(result.Stack);
        Assert.AreEqual(kind, result.Refusal?.Kind);
        CollectionAssert.AreEqual(names, result.Refusal!.Names.ToArray());
    }

    static Fork Build(params Change[] changes)
    {
        var stack = Fork.On(Upstream);
        foreach (var change in changes)
        {
            stack = stack.Add(change).Stack ?? throw new InvalidOperationException($"{change.Slug} was refused");
        }
        return stack;
    }

    [TestMethod]
    public void IndependentChangesAreOrderedBySlug()
    {
        var stack = Build(Make("zed_last_one", "a.cs", "a0", "a1"), Make("abc_first_one", "b.cs", "b0", "b1"));

        AssertOrder(stack, "abc_first_one", "zed_last_one");
    }

    [TestMethod]
    public void GroupComesBeforeSlug()
    {
        var stack = Build(Make("abc_first_one", "a.cs", "a0", "a1", group: "z"), Make("zed_last_one", "b.cs", "b0", "b1", group: "a"));

        AssertOrder(stack, "zed_last_one", "abc_first_one");
    }

    [TestMethod]
    public void AChangeComesAfterItsDependency()
    {
        var stack = Build(Make("zed_base_one", "a.cs", "a0", "a1"), Make("abc_on_top", "a.cs", "a1", "a2", dependsOn: "zed_base_one"));

        AssertOrder(stack, "zed_base_one", "abc_on_top");
    }

    [TestMethod]
    public void InnerWavesComeFirst()
    {
        var stack = Build(Make("abc_outer_one", "a.cs", "a0", "a1", wave: 2), Make("zed_inner_one", "b.cs", "b0", "b1", wave: 1));

        AssertOrder(stack, "zed_inner_one", "abc_outer_one");
    }

    [TestMethod]
    public void ADuplicateSlugIsRefused()
    {
        var stack = Build(Make("one_two_three", "a.cs", "a0", "a1"));

        var result = stack.Add(Make("one_two_three", "b.cs", "b0", "b1"));

        AssertRefused(result, RefusalKind.DuplicateSlug, "one_two_three");
    }

    [TestMethod]
    public void AnUnknownDependencyIsRefused()
    {
        var result = Fork.On(Upstream).Add(Make("one_two_three", "a.cs", "a0", "a1", dependsOn: "not_here_yet"));

        AssertRefused(result, RefusalKind.UnknownChange, "not_here_yet");
    }

    [TestMethod]
    public void ADependencyOnAnOuterWaveIsRefused()
    {
        var stack = Build(Make("outer_wave_one", "a.cs", "a0", "a1", wave: 3));

        var result = stack.Add(Make("inner_wave_one", "b.cs", "b0", "b1", wave: 1, dependsOn: "outer_wave_one"));

        AssertRefused(result, RefusalKind.OuterWaveDependency, "inner_wave_one", "outer_wave_one");
    }

    [TestMethod]
    public void ACycleIsRefusedNamingItsChanges()
    {
        var stack = Build(Make("first_in_cycle", "a.cs", "a0", "a1"), Make("second_in_cycle", "a.cs", "a1", "a2", dependsOn: "first_in_cycle"));

        var result = stack.AddDependency("first_in_cycle", "second_in_cycle");

        AssertRefused(result, RefusalKind.Cycle, "first_in_cycle", "second_in_cycle");
    }

    [TestMethod]
    public void ALongerCycleIsRefusedNamingEveryChangeInIt()
    {
        var stack = Build(
            Make("cycle_one", "a.cs", "a0", "a1"),
            Make("cycle_two", "a.cs", "a1", "a2", dependsOn: "cycle_one"),
            Make("cycle_three", "a.cs", "a2", "a3", dependsOn: "cycle_two"));

        var result = stack.AddDependency("cycle_one", "cycle_three");

        AssertRefused(result, RefusalKind.Cycle, "cycle_one", "cycle_three", "cycle_two");
    }

    [TestMethod]
    public void ADependencyOnAnUnknownChangeIsRefused()
    {
        var stack = Build(Make("abc_first_one", "a.cs", "a0", "a1"));

        var result = stack.AddDependency("abc_first_one", "missing_one");

        AssertRefused(result, RefusalKind.UnknownChange, "missing_one");
    }

    [TestMethod]
    public void AChangeWithNoDependencyListIsAdded()
    {
        var result = Fork.On(Upstream).Add(new Change("no_list", 1, "g", default, [new Edit("a.cs", "a0", "a1")]));

        Assert.IsNotNull(result.Stack);
        Assert.IsEmpty(result.Stack.Changes["no_list"].DependsOn);
    }

    [TestMethod]
    public void AddingADependencyReorders()
    {
        var stack = Build(Make("abc_first_one", "a.cs", "a0", "a1"), Make("zed_last_one", "b.cs", "b0", "b1"));

        var reordered = stack.AddDependency("abc_first_one", "zed_last_one").Stack!;

        AssertOrder(reordered, "zed_last_one", "abc_first_one");
    }

    [TestMethod]
    public void RemovingADependencyReorders()
    {
        var stack = Build(Make("zed_last_one", "b.cs", "b0", "b1"), Make("abc_first_one", "a.cs", "a0", "a1", dependsOn: "zed_last_one"));

        var reordered = stack.RemoveDependency("abc_first_one", "zed_last_one").Stack!;

        AssertOrder(reordered, "abc_first_one", "zed_last_one");
    }

    [TestMethod]
    public void RetiringAChangeOthersNeedIsRefused()
    {
        var stack = Build(Make("zed_base_one", "a.cs", "a0", "a1"), Make("abc_on_top", "a.cs", "a1", "a2", dependsOn: "zed_base_one"));

        var result = stack.Retire("zed_base_one");

        AssertRefused(result, RefusalKind.HasDependents, "abc_on_top");
    }

    [TestMethod]
    public void RetiringRemovesTheChange()
    {
        var stack = Build(Make("one_two_three", "a.cs", "a0", "a1"));

        var retired = stack.Retire("one_two_three").Stack!;

        Assert.IsEmpty(retired.Changes);
        Assert.AreEqual(Upstream, retired.Apply().Tree);
    }

    [TestMethod]
    public void ApplyBuildsTheTree()
    {
        var stack = Build(Make("zed_base_one", "a.cs", "a0", "a1"), Make("abc_on_top", "a.cs", "a1", null, dependsOn: "zed_base_one"));

        Assert.AreEqual(Tree.Of([new("b.cs", "b0")]), stack.Apply().Tree);
    }

    [TestMethod]
    public void ApplyStopsAtAConflict()
    {
        var stack = Build(Make("one_two_three", "a.cs", "a9", "a1"));

        var result = stack.Apply();

        Assert.IsNull(result.Tree);
        Assert.AreEqual("one_two_three", result.ConflictSlug);
        Assert.AreEqual("a.cs", result.ConflictPath);
    }

    [TestMethod]
    public void RebaselineReplaysOntoNewUpstream()
    {
        var stack = Build(Make("one_two_three", "a.cs", "a0", "a1"));

        var result = stack.Rebaseline(Upstream.With("b.cs", "b1"));

        Assert.IsEmpty(result.Retired);
        Assert.AreEqual(Tree.Of([new("a.cs", "a1"), new("b.cs", "b1")]), result.Stack?.Apply().Tree);
    }

    [TestMethod]
    public void RebaselineRetiresAChangeUpstreamHas()
    {
        var stack = Build(Make("zed_base_one", "a.cs", "a0", "a1"), Make("abc_on_top", "a.cs", "a1", "a2", dependsOn: "zed_base_one"));

        var result = stack.Rebaseline(Upstream.With("a.cs", "a1"));

        Assert.AreEqual("zed_base_one", string.Join(", ", result.Retired));
        Assert.IsEmpty(result.Stack!.Changes["abc_on_top"].DependsOn);
        Assert.AreEqual(stack.Apply().Tree, result.Stack.Apply().Tree);
    }

    [TestMethod]
    public void RebaselineKeepsARevertOfAnEarlierChange()
    {
        var stack = Build(Make("add_feature", "a.cs", "a0", "a1"), Make("revert_feature", "a.cs", "a1", "a0", dependsOn: "add_feature"));

        var result = stack.Rebaseline(Upstream);

        Assert.IsEmpty(result.Retired);
        Assert.AreEqual(stack.Apply().Tree, result.Stack?.Apply().Tree);
    }

    [TestMethod]
    public void RebaselineStopsAtAConflict()
    {
        var stack = Build(Make("one_two_three", "a.cs", "a0", "a1"));

        var result = stack.Rebaseline(Upstream.With("a.cs", "a5"));

        Assert.IsNull(result.Stack);
        Assert.AreEqual("one_two_three", result.StoppedSlug);
    }
}
