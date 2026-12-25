using Oxbow.Core.Git;

namespace Oxbow.Core.Tests.Git;

[TestClass]
public sealed class BackupsTests
{
    [TestMethod]
    public void TheBackupIsNamedByUtcTime() =>
        Assert.AreEqual(
            "refs/oxbow/backup/20261123T063005Z",
            Backups.Ref(new DateTimeOffset(2026, 11, 23, 7, 30, 5, TimeSpan.FromHours(1))));
}
