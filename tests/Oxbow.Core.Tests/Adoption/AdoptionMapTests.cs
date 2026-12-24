using Oxbow.Core.Adoption;

namespace Oxbow.Core.Tests.Adoption;

[TestClass]
public sealed class AdoptionMapTests
{
    [TestMethod]
    public void AMapReadsNumbersSlugsAndGroups()
    {
        var (map, problems) = AdoptionMap.Parse("# number, slug, group\n0001\tpackage_the_library\tpackaging\n\n0002\tfix_page_reads\t\n");

        Assert.IsEmpty(problems);
        Assert.AreEqual(new AdoptionEntry(1, "package_the_library", "packaging"), map!.Find(1));
        Assert.AreEqual(new AdoptionEntry(2, "fix_page_reads", null), map.Find(2));
        Assert.IsNull(map.Find(3));
    }

    [TestMethod]
    public void AMapRefusesBadLinesBadSlugsAndRepeats()
    {
        var (map, problems) = AdoptionMap.Parse(
            "0001\tpackage_the_library\n" +
            "two\tfix_page_reads\n" +
            "0003\tFixPageReads\n" +
            "0004\tpackage_the_library\n" +
            "0001\tfix_other_thing\n");

        Assert.IsNull(map);
        CollectionAssert.AreEqual(
            new[]
            {
                "line 2 is not NNNN<TAB>slug<TAB>group",
                "line 3: 'FixPageReads' is not three lower-case words joined by underscores",
                "line 4: 'package_the_library' is already the slug of 0001",
                "line 5: 0001 appears twice",
            },
            problems.ToArray());
    }

    [TestMethod]
    public void AMapMustNameEveryChangeOfTheStackAndNoOther()
    {
        var (map, _) = AdoptionMap.Parse("0001\tpackage_the_library\n0003\tfix_page_reads\n");

        CollectionAssert.AreEqual(
            new[] { "0002 is in the stack but not the map", "0003 is in the map but not the stack" },
            map!.Check([1, 2]).ToArray());
        Assert.IsEmpty(map.Check([1, 3]));
    }

    [TestMethod]
    public void AGroupNoRecordCouldHoldIsRefused()
    {
        var (map, problems) = AdoptionMap.Parse("0001\tpackage_the_library\t\"core\" # legacy\n");

        Assert.IsNull(map);
        Assert.AreEqual("line 1: the group '\"core\" # legacy' cannot be written in a record", problems.Single());
    }
}
