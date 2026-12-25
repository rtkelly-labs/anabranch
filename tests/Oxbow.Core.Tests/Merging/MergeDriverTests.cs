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

    [TestMethod]
    public void AKeyConflictTheLineMergeWouldHideLeavesBothSidesMarked()
    {
        // Both sides add the key "new", at different places with different values: the lines merge, the keys do not.
        static string E(string member, string sha) => $"  {{\"file\": \"A.cs\", \"member\": \"{member}\", \"sha256\": \"{sha}\"}}";
        string[] entries = [E("M1", "1"), E("M2", "2"), E("M3", "3"), E("M4", "4"), E("M5", "5")];
        static string Manifest(IEnumerable<string> entries) => "[\n" + string.Join(",\n", entries) + "\n]\n";
        var head = Manifest(entries);
        var oursText = Manifest([E("New", "x"), .. entries]);
        var theirsText = Manifest([.. entries[..3], E("New", "y"), .. entries[3..]]);
        var (ancestor, ours, theirs) = Files(head, oursText, theirsText);
        using var log = new StringWriter();

        var clean = MergeDriver.Run(Strategy, ancestor, ours, theirs, "manifest.json", log);

        if (!clean)
        {
            Assert.AreEqual($"<<<<<<< ours\n{oursText}=======\n{theirsText}>>>>>>> theirs\n", File.ReadAllText(ours), log.ToString());
        }
        else
        {
            Assert.Fail("expected a conflict: " + File.ReadAllText(ours));
        }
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

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void AByteOrderMarkIsKeptWhenThereIsOne(bool marked)
    {
        static string Manifest(string sha) => $"[\n  {{\"member\": \"é\", \"sha256\": \"{sha}\"}}\n]\n";
        var (ancestor, ours, theirs) = Files(Manifest("old"), Manifest("old"), Manifest("new"));
        var encoding = new System.Text.UTF8Encoding(marked);
        File.WriteAllText(ours, Manifest("old"), encoding);
        using var log = new StringWriter();

        Assert.IsTrue(MergeDriver.Run(Strategy, ancestor, ours, theirs, "manifest.json", log), log.ToString());
        CollectionAssert.AreEqual((byte[])[.. encoding.Preamble, .. encoding.GetBytes(Manifest("new"))], File.ReadAllBytes(ours));
    }

    [TestMethod]
    public void AFileThatIsNotUtf8IsMergedByLines()
    {
        var (ancestor, ours, theirs) = Files("", "", "");
        byte[] text = [.. "a\nb\nc\nd\n"u8, 0xE9, (byte)'\n'];
        File.WriteAllBytes(ancestor, text);
        File.WriteAllBytes(ours, text);
        File.WriteAllBytes(theirs, [(byte)'A', .. text[1..]]);
        using var log = new StringWriter();

        Assert.IsTrue(MergeDriver.Run(Strategy, ancestor, ours, theirs, "notes.txt", log));
        CollectionAssert.AreEqual((byte[])[(byte)'A', .. text[1..]], File.ReadAllBytes(ours));
        Assert.Contains("not UTF-8", log.ToString());
    }
}
