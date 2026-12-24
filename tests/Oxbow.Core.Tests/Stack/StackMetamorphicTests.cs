using CsCheck;
using Oxbow.Core.Stack;

namespace Oxbow.Core.Tests.Stack;

/// <summary>
/// Metamorphic properties (Chen et al., "Metamorphic Testing: A Review of Challenges and Opportunities", ACM
/// Computing Surveys 2018): no model says what the tree should be, but two ways of reaching it must agree. Each stack
/// is well formed: a change that edits a file depends on the last change before it that edited the same file, so the
/// changes on one file form a chain and the stack applies.
/// </summary>
[TestClass]
public sealed class StackMetamorphicTests
{
    /// <summary>One change to build: its wave and group, and the files it sets.</summary>
    sealed record Spec(int Wave, int Group, (int Path, int Content)[] Edits);

    /// <summary>A built stack, and for each change whether it was the first to edit every file it edits.</summary>
    sealed record Built(Fork Fork, List<string> FirstToEdit);

    static readonly Gen<Spec> Specs = Gen.Select(
        Gen.Int[1, 3], Gen.Int[0, StackGen.Groups.Length - 1],
        Gen.Select(Gen.Int[0, StackGen.Paths.Length - 1], Gen.Int[0, StackGen.Contents.Length - 1]).Array[1, 2],
        (wave, group, edits) => new Spec(wave, group, edits));

    static readonly Gen<(Tree Upstream, Spec[] Specs)> Stacks = Gen.Select(StackGen.Upstream, Specs.Array[1, StackGen.Slugs.Length]);

    static Built Build(Tree upstream, Spec[] specs, string[] slugs, string[] groups)
    {
        var fork = Fork.On(upstream);
        var lastToEdit = new Dictionary<string, string>(StringComparer.Ordinal);
        var firstToEdit = new List<string>();
        for (var i = 0; i < specs.Length; i++)
        {
            var top = fork.Apply().Tree ?? throw new InvalidOperationException("a well-formed stack applies");
            var edits = specs[i].Edits.DistinctBy(e => e.Path)
                .Select(e => new Edit(StackGen.Paths[e.Path], top[StackGen.Paths[e.Path]], StackGen.Contents[e.Content]))
                .ToList();
            var dependsOn = edits.Where(e => lastToEdit.ContainsKey(e.Path)).Select(e => lastToEdit[e.Path]).Distinct().ToList();
            var wave = dependsOn.Select(d => fork.Changes[d].Wave).Append(specs[i].Wave).Max();
            var change = new Change(slugs[i], wave, groups[specs[i].Group], [.. dependsOn], [.. edits]);
            fork = fork.Add(change).Stack ?? throw new InvalidOperationException($"{change} was refused");
            if (dependsOn.Count == 0)
            {
                firstToEdit.Add(change.Slug);
            }
            foreach (var edit in edits)
            {
                lastToEdit[edit.Path] = change.Slug;
            }
        }
        return new Built(fork, firstToEdit);
    }

    /// <summary>Two stacks are the same when they have the same upstream and the same changes in the same order.</summary>
    static void AssertSame(Fork expected, Fork actual, string message)
    {
        Assert.AreEqual(expected.Upstream, actual.Upstream, $"{message}: upstream");
        Assert.AreEqual(string.Join(", ", expected.Order()), string.Join(", ", actual.Order()), $"{message}: order");
        Assert.AreEqual(
            string.Join("\n", expected.Changes.Values), string.Join("\n", actual.Changes.Values), $"{message}: changes");
    }

    static string Print(Tree upstream, Spec[] specs) =>
        $"upstream {upstream}\n" + string.Join("\n", specs.Select((s, i) =>
            $"  {i + 1}. wave {s.Wave}, {StackGen.Groups[s.Group]}: " +
            string.Join(", ", s.Edits.Select(e => $"{StackGen.Paths[e.Path]}={StackGen.Contents[e.Content] ?? "-"}"))));

    /// <summary>
    /// Independent changes can be applied in either order: renaming the changes and their groups reorders those that
    /// do not depend on each other, and must leave the tree the same.
    /// </summary>
    [TestMethod]
    public void RenamingChangesDoesNotChangeTheTree() =>
        Gen.Select(Stacks, Gen.Shuffle(StackGen.Slugs), Gen.Shuffle(StackGen.Groups))
            .Sample(
                (stack, slugs, groups) =>
                {
                    var original = Build(stack.Upstream, stack.Specs, StackGen.Slugs, StackGen.Groups).Fork;
                    var renamed = Build(stack.Upstream, stack.Specs, slugs, groups).Fork;
                    Assert.AreEqual(original.Apply().Tree, renamed.Apply().Tree);
                },
                print: t => $"{Print(t.Item1.Upstream, t.Item1.Specs)}\nslugs {string.Join(", ", t.Item2)}, groups {string.Join(", ", t.Item3)}");

    /// <summary>Rebaselining onto the upstream the stack is already on retires nothing that matters and changes nothing.</summary>
    [TestMethod]
    public void RebaseliningOntoTheSameUpstreamChangesNothing() =>
        Stacks.Sample(
            stack =>
            {
                var fork = Build(stack.Upstream, stack.Specs, StackGen.Slugs, StackGen.Groups).Fork;
                var result = fork.Rebaseline(stack.Upstream);
                Assert.IsNotNull(result.Stack, $"stopped on {result.StoppedSlug}");
                Assert.AreEqual(fork.Apply().Tree, result.Stack.Apply().Tree, $"retired {string.Join(", ", result.Retired)}");
            },
            print: stack => Print(stack.Upstream, stack.Specs));

    /// <summary>
    /// Retiring a change upstream already has leaves the result unchanged: when upstream takes in a change that was
    /// the first to edit its files, the rebaseline retires it and the tree is the same as before.
    /// </summary>
    [TestMethod]
    public void UpstreamTakingAChangeInLeavesTheTreeUnchanged() =>
        Gen.Select(Stacks, Gen.Int[0, StackGen.Slugs.Length - 1])
            .Sample(
                (stack, pick) =>
                {
                    var built = Build(stack.Upstream, stack.Specs, StackGen.Slugs, StackGen.Groups);
                    var absorbed = built.FirstToEdit[pick % built.FirstToEdit.Count];
                    var upstream = stack.Upstream;
                    foreach (var edit in built.Fork.Changes[absorbed].Edits)
                    {
                        upstream = upstream.With(edit.Path, edit.After);
                    }
                    var result = built.Fork.Rebaseline(upstream);
                    Assert.IsNotNull(result.Stack, $"stopped on {result.StoppedSlug}");
                    Assert.IsTrue(result.Retired.Contains(absorbed), $"{absorbed} is retired");
                    Assert.AreEqual(built.Fork.Apply().Tree, result.Stack.Apply().Tree, $"took in {absorbed}, retired {string.Join(", ", result.Retired)}");
                },
                print: t => $"{Print(t.Item1.Upstream, t.Item1.Specs)}\nupstream takes in change {t.Item2}");

    /// <summary>Adding a change on top of the stack and then retiring it gives back the stack it was added to.</summary>
    [TestMethod]
    public void AddingAChangeAndRetiringItChangesNothing() =>
        Gen.Select(StackGen.Upstream, Specs.Array[2, StackGen.Slugs.Length])
            .Sample(
                (upstream, specs) =>
                {
                    var before = Build(upstream, specs[..^1], StackGen.Slugs, StackGen.Groups).Fork;
                    var after = Build(upstream, specs, StackGen.Slugs, StackGen.Groups).Fork;
                    var retired = after.Retire(StackGen.Slugs[specs.Length - 1]);
                    Assert.IsNotNull(retired.Stack, $"refused: {retired.Refusal}");
                    AssertSame(before, retired.Stack, "retired the last change");
                },
                print: t => Print(t.Item1, t.Item2));

    /// <summary>
    /// Making a later change depend on an earlier one is always accepted, since the earlier one is in the same wave
    /// or an inner one and cannot reach the later. It may reorder the stack, but it must leave the tree the same.
    /// </summary>
    [TestMethod]
    public void AddingADependencyOnAnEarlierChangeLeavesTheTreeUnchanged() =>
        Gen.Select(Stacks, Gen.Int[0, 99], Gen.Int[0, 99])
            .Sample(
                (stack, later, earlier) =>
                {
                    var fork = Build(stack.Upstream, stack.Specs, StackGen.Slugs, StackGen.Groups).Fork;
                    var order = fork.Order();
                    if (order.Length < 2)
                    {
                        return;
                    }
                    var to = 1 + (later % (order.Length - 1));
                    var from = earlier % to;
                    var result = fork.AddDependency(order[to], order[from]);
                    if (result.Refusal?.Kind == RefusalKind.DependencyUnchanged)
                    {
                        return;
                    }
                    Assert.IsNotNull(result.Stack, $"{order[to]} after {order[from]} refused: {result.Refusal}");
                    Assert.AreEqual(fork.Apply().Tree, result.Stack.Apply().Tree, $"{order[to]} after {order[from]}");
                },
                print: t => $"{Print(t.Item1.Upstream, t.Item1.Specs)}\nlater {t.Item2}, earlier {t.Item3}");

    /// <summary>
    /// Splitting a change that edits two files into two changes, one for each file, gives the same tree. The second
    /// half depends on whatever last edited its file, as every change in a well-formed stack does.
    /// </summary>
    [TestMethod]
    public void SplittingAChangeLeavesTheTreeUnchanged() =>
        Gen.Select(StackGen.Upstream, Specs.Array[1, StackGen.Slugs.Length - 1], Gen.Int[0, 99])
            .Sample(
                (upstream, specs, pick) =>
                {
                    var splittable = Enumerable.Range(0, specs.Length)
                        .Where(i => specs[i].Edits.DistinctBy(e => e.Path).Count() == 2)
                        .ToList();
                    if (splittable.Count == 0)
                    {
                        return;
                    }
                    var at = splittable[pick % splittable.Count];
                    var (wave, group, edits) = (specs[at].Wave, specs[at].Group, specs[at].Edits);
                    Spec[] split = [.. specs[..at], new(wave, group, [edits[0]]), new(wave, group, [edits[1]]), .. specs[(at + 1)..]];
                    var whole = Build(upstream, specs, StackGen.Slugs, StackGen.Groups).Fork;
                    var halves = Build(upstream, split, StackGen.Slugs, StackGen.Groups).Fork;
                    Assert.AreEqual(whole.Apply().Tree, halves.Apply().Tree, $"split change {at + 1}");
                },
                print: t => $"{Print(t.Item1, t.Item2)}\nsplit {t.Item3}");
}
