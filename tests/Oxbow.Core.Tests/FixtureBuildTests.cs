using Oxbow.Fixture;

namespace Oxbow.Core.Tests;

[TestClass]
public sealed class FixtureBuildTests
{
    [TestMethod]
    public void ADirectoryWithFilesInItIsRefusedAndLeftAlone()
    {
        var directory = Directory.CreateTempSubdirectory("oxbow-tests").FullName;
        try
        {
            var readme = Path.Combine(directory, "README.md");
            File.WriteAllText(readme, "mine");

            Assert.ThrowsExactly<OxbowException>(() => FixtureProject.Build(directory));

            Assert.AreEqual("mine", File.ReadAllText(readme));
            Assert.HasCount(1, Directory.GetFileSystemEntries(directory));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}
