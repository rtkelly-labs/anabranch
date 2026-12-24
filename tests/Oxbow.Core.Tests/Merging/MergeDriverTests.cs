using Oxbow.Core.Merging;

namespace Oxbow.Core.Tests.Merging;

/// <summary>A file the keyed merge declines falls back to git's line merge.</summary>
[TestClass]
public sealed class MergeDriverTests
{
    private const string Strategy = "keyed-lines:values=sha256";

    private static readonly string Directory = Path.Combine(Path.GetTempPath(), "oxbow-tests", Guid.NewGuid().ToString("N"));

    [ClassCleanup]
    public static void Cleanup()
    {
        if (System.IO.Directory.Exists(Directory))
        {
            System.IO.Directory.Delete(Directory, recursive: true);
        }
    }

    [TestMethod]
    public void ADeclinedFileWithSeparateEditsMergesByLines()
    {
        var (ancestor, ours, theirs) = Files("a\nb\nc\nd\ne\n", "A\nb\nc\nd\ne\n", "a\nb\nc\nd\nE\n");
        using var log = new StringWriter();

        Assert.IsTrue(MergeDriver.Run(Strategy, ancestor, ours, theirs, "notes.txt", log));
        Assert.AreEqual("A\nb\nc\nd\nE\n", File.ReadAllText(ours));
        Assert.Contains("merged by lines", log.ToString());
    }

    [TestMethod]
    public void ADeclinedFileWithClashingEditsGetsConflictMarkers()
    {
        var (ancestor, ours, theirs) = Files("a\n", "ours\n", "theirs\n");
        using var log = new StringWriter();

        Assert.IsFalse(MergeDriver.Run(Strategy, ancestor, ours, theirs, "notes.txt", log));
        Assert.Contains("<<<<<<< ours", File.ReadAllText(ours));
    }

    private static (string Ancestor, string Ours, string Theirs) Files(string ancestor, string ours, string theirs)
    {
        var dir = Path.Combine(Directory, Guid.NewGuid().ToString("N"));
        System.IO.Directory.CreateDirectory(dir);
        var paths = (Path.Combine(dir, "O"), Path.Combine(dir, "A"), Path.Combine(dir, "B"));
        File.WriteAllText(paths.Item1, ancestor);
        File.WriteAllText(paths.Item2, ours);
        File.WriteAllText(paths.Item3, theirs);
        return paths;
    }
}
