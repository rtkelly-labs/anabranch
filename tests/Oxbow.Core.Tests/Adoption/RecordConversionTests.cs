using Oxbow.Core.Adoption;
using Oxbow.Core.Records;

namespace Oxbow.Core.Tests.Adoption;

[TestClass]
public sealed class RecordConversionTests
{
    private static readonly AdoptionMap Map =
        AdoptionMap.Parse("0001\tpackage_the_library\tpackaging\n0002\tfix_page_reads\t\n").Map!;

    [TestMethod]
    public void ARecordGainsItsSlugAndGroupAndKeepsWhatOxbowKnows()
    {
        var text = "---\ntitle: Package the library\nkind: code\nstatus: proposed-upstream\nevidence: benchmark\nupstream: \"aloneguid/parquet-dotnet#1\"\n---\n\n# Package\n\nBody, untouched.\n";

        var converted = RecordConversion.Convert("docs/changes/0001-package.md", text, Map.Find(1)!, Map);

        Assert.AreEqual(
            "---\nslug: package_the_library\ntitle: Package the library\nkind: code\nstatus: offered\nevidence: benchmark\nupstream: \"aloneguid/parquet-dotnet#1\"\ngroup: packaging\n---\n\n# Package\n\nBody, untouched.\n",
            converted.Text);
        Assert.IsEmpty(converted.Dropped);
        var (record, problems) = ChangeRecord.Parse("changes/package_the_library.md", converted.Text);
        Assert.IsEmpty(problems);
        Assert.AreEqual("package_the_library", record!.Slug);
    }

    [TestMethod]
    public void DependenciesBecomeSlugsAndUnknownFieldsAreDroppedAndReported()
    {
        var text = "---\ntitle: Fix page reads\nkind: code\nstatus: upstreamed\npr: 4\ndepends_on: [0001]\n---\nBody\n";

        var converted = RecordConversion.Convert("docs/changes/0002-fix.md", text, Map.Find(2)!, Map);

        Assert.AreEqual(
            "---\nslug: fix_page_reads\ntitle: Fix page reads\nkind: code\nstatus: released\ndepends_on: [package_the_library]\n---\nBody\n",
            converted.Text);
        Assert.AreEqual(new DroppedField("fix_page_reads", "pr", "4"), converted.Dropped.Single());
    }

    [TestMethod]
    [DataRow("---\r\ntitle: Fix\r\nstatus: fork-only\r\n---\r\nBody\r\nmore", "---\r\nslug: fix_page_reads\r\ntitle: Fix\r\nstatus: fork-only\r\n---\r\nBody\r\nmore")]
    [DataRow("---\ntitle: Fix\nstatus: fork-only\n---\nBody\r\n\n\n", "---\nslug: fix_page_reads\ntitle: Fix\nstatus: fork-only\n---\nBody\r\n\n\n")]
    [DataRow("---\rtitle: Fix\rstatus: fork-only\r---\rBody\r", "---\rslug: fix_page_reads\rtitle: Fix\rstatus: fork-only\r---\rBody\r")]
    [DataRow("---\ntitle: Fix\nstatus: fork-only\n---", "---\nslug: fix_page_reads\ntitle: Fix\nstatus: fork-only\n---")]
    public void TheBodyIsKeptByteForByteAndTheFrontmatterKeepsItsLineEnding(string text, string expected) =>
        Assert.AreEqual(expected, RecordConversion.Convert("docs/changes/0002-fix.md", text, Map.Find(2)!, Map).Text);

    [TestMethod]
    public void ADependsOnThatIsNotAListIsRefused()
    {
        var error = Assert.ThrowsExactly<OxbowException>(() =>
            RecordConversion.Convert("docs/changes/0002-fix.md", "---\ntitle: Fix\nstatus: fork-only\ndepends_on: 0001\n---\n", Map.Find(2)!, Map));

        Assert.Contains("not a list", error.Message);
    }

    [TestMethod]
    public void AStatusWithNoEquivalentIsRefusedNamingTheRecord()
    {
        var error = Assert.ThrowsExactly<OxbowException>(() =>
            RecordConversion.Convert("docs/changes/0002-fix.md", "---\ntitle: Fix\nstatus: superseded\n---\n", Map.Find(2)!, Map));

        Assert.AreEqual("docs/changes/0002-fix.md: status 'superseded' has no equivalent; change it before adopting", error.Message);
    }

    [TestMethod]
    public void ADependencyOutsideTheMapIsRefused()
    {
        var error = Assert.ThrowsExactly<OxbowException>(() =>
            RecordConversion.Convert("docs/changes/0002-fix.md", "---\ntitle: Fix\nstatus: fork-only\ndepends_on: [7]\n---\n", Map.Find(2)!, Map));

        Assert.AreEqual("docs/changes/0002-fix.md: depends_on names 7, which is not in the map", error.Message);
    }

    [TestMethod]
    public void AGroupIsQuotedWhenARecordNeedsIt()
    {
        var map = AdoptionMap.Parse("0002\tfix_page_reads\tcore # legacy\n").Map!;

        var converted = RecordConversion.Convert("docs/changes/0002-fix.md", "---\ntitle: Fix\nkind: code\nstatus: fork-only\n---\n", map.Find(2)!, map);

        Assert.AreEqual("core # legacy", ChangeRecord.Parse("changes/fix_page_reads.md", converted.Text).Record!.Group);
    }
}
