using Oxbow.Core.Adoption;

namespace Oxbow.Core.Tests.Adoption;

[TestClass]
public sealed class SubjectRewriteTests
{
    private static readonly AdoptionMap Map = AdoptionMap.Parse("0001\tpackage_the_library\n").Map!;

    [TestMethod]
    [DataRow("lake(0001): package the library\n\nBody names lake(0001).\n", "fork(package_the_library): package the library\n\nBody names lake(0001).\n")]
    [DataRow("fixup! lake(0001): package the library\n", "fixup! fork(package_the_library): package the library\n")]
    [DataRow("amend! squash! lake(0001): package", "amend! squash! fork(package_the_library): package")]
    [DataRow("amend! lake(0001): package\n\nlake(0001): package it well\n\nBody.\n", "amend! fork(package_the_library): package\n\nfork(package_the_library): package it well\n\nBody.\n")]
    [DataRow("lake(0002): not in the map\n", "lake(0002): not in the map\n")]
    [DataRow("docs: no change\n", "docs: no change\n")]
    [DataRow("lake(one): not a number\n", "lake(one): not a number\n")]
    public void TheSubjectIsRewrittenAndTheBodyLeftAlone(string message, string expected) =>
        Assert.AreEqual(expected, SubjectRewrite.Rewrite(message, "lake", "fork", Map));

    [TestMethod]
    public void TheNumberIsReadUnderFixupVerbs()
    {
        Assert.AreEqual(12, SubjectRewrite.NumberOf("lake", "squash! fixup! lake(0012): title"));
        Assert.IsNull(SubjectRewrite.NumberOf("lake", "fork(0012): title"));
    }

    [TestMethod]
    [DataRow("0003-fix-reads.md", 3)]
    [DataRow("README.md", null)]
    [DataRow("0003-fix-reads.txt", null)]
    [DataRow("x003-fix.md", null)]
    public void ARecordFileIsNamedByItsNumber(string name, int? number) =>
        Assert.AreEqual(number, RecordAdoption.RecordNumber(name));
}
