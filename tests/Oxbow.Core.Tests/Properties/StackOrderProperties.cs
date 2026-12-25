using CsCheck;
using Oxbow.Core.Stack;

namespace Oxbow.Core.Tests.Properties;

/// <summary>What the derived order always is, whatever the records say.</summary>
[TestClass]
public sealed class StackOrderProperties
{
    [TestMethod]
    public void EveryChangeIsPlacedOnceOrNamedInACycle() =>
        Generators.Records.Sample(records =>
        {
            var result = StackOrder.Derive(records);
            var placed = result.Slugs.ToList();
            var cyclic = result.Cycles.SelectMany(cycle => cycle).ToHashSet(StringComparer.Ordinal);

            Assert.AreEqual(placed.Count, placed.Distinct(StringComparer.Ordinal).Count(), "a change is placed once");
            foreach (var record in records)
            {
                // A change that waits on a cycle is neither placed nor in it; one that is in a cycle is never placed.
                Assert.IsFalse(placed.Contains(record.Slug) && cyclic.Contains(record.Slug), record.Slug);
            }

            if (result.Cycles.Count == 0)
            {
                CollectionAssert.AreEquivalent(records.Select(record => record.Slug).ToList(), placed);
            }
            else
            {
                Assert.IsLessThan(records.Count, placed.Count, "a cycle keeps its changes out of the order");
            }
        });

    [TestMethod]
    public void AChangeComesAfterEverythingItDependsOn() =>
        Generators.Records.Sample(records =>
        {
            var order = StackOrder.Derive(records).Slugs.ToList();
            var known = records.Select(record => record.Slug).ToHashSet(StringComparer.Ordinal);
            foreach (var record in records.Where(record => order.Contains(record.Slug)))
            {
                foreach (var dependency in record.DependsOn.Where(known.Contains))
                {
                    var at = order.IndexOf(dependency);
                    Assert.IsTrue(at >= 0 && at < order.IndexOf(record.Slug), $"{dependency} before {record.Slug}");
                }
            }
        });

    [TestMethod]
    public void TheOrderDoesNotDependOnTheOrderTheRecordsAreReadIn() =>
        Gen.Select(Generators.Records, Gen.Int).Sample((records, seed) =>
        {
            var shuffled = records.ToList();
            new Random(seed).Shuffle(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(shuffled));

            var one = StackOrder.Derive(records);
            var other = StackOrder.Derive(shuffled);

            CollectionAssert.AreEqual(one.Slugs.ToList(), other.Slugs.ToList());
            Assert.AreEqual(one.Cycles.Count == 0, other.Cycles.Count == 0);
        });

    [TestMethod]
    public void WithoutACycleEachPlaceGoesToTheLowestChangeThatIsReady() =>
        Generators.AcyclicRecords.Sample(records =>
        {
            var result = StackOrder.Derive(records);
            Assert.IsEmpty(result.Cycles);

            var bySlug = records.ToDictionary(record => record.Slug, StringComparer.Ordinal);
            var done = new HashSet<string>(StringComparer.Ordinal);
            foreach (var slug in result.Slugs)
            {
                var ready = records
                    .Where(record => !done.Contains(record.Slug) && record.DependsOn.Where(bySlug.ContainsKey).All(done.Contains))
                    .OrderBy(record => record.Group ?? "", StringComparer.Ordinal)
                    .ThenBy(record => record.Slug, StringComparer.Ordinal)
                    .First();
                Assert.AreEqual(ready.Slug, slug, "group, then slug, among the changes whose dependencies are placed");
                done.Add(slug);
            }
        });
}
