using Oxbow.Core.Records;

namespace Oxbow.Core.Tests.Records;

[TestClass]
public sealed class FlatFrontmatterReaderTests
{
    [TestMethod]
    [DataRow("key: value", "value")]
    [DataRow("key:   spaced   ", "spaced")]
    [DataRow("key: value # comment", "value")]
    [DataRow("key: value#not a comment", "value#not a comment")]
    [DataRow("key: \"quoted # kept\" # dropped", "quoted # kept")]
    [DataRow("key: \"\"", "")]
    [DataRow("key: a: b", "a: b")]
    [DataRow("key: # comment", "")]
    [DataRow("key: \"# quoted\"", "# quoted")]
    public void ReadsText(string line, string expected)
    {
        var frontmatter = FlatFrontmatterReader.Instance.Read($"---\n{line}\n---\n");

        Assert.IsEmpty(frontmatter.Problems);
        Assert.AreEqual(expected, frontmatter.Fields["key"].Text);
        Assert.IsNull(frontmatter.Fields["key"].Items);
    }

    [TestMethod]
    [DataRow("key: \"say \\\"hi\\\" there\"")]
    [DataRow("key: \"quoted\" and more")]
    [DataRow("key: 'it: x # y'")]
    [DataRow("key: >-")]
    [DataRow("key: |")]
    public void RefusesTheYamlItWouldMisread(string line)
    {
        var frontmatter = FlatFrontmatterReader.Instance.Read($"---\n{line}\n---\n");

        Assert.HasCount(1, frontmatter.Problems);
    }

    [TestMethod]
    [DataRow("key: [a, b]", new[] { "a", "b" })]
    [DataRow("key: [ a ,b, ]", new[] { "a", "b" })]
    [DataRow("key: [] # none", new string[0])]
    public void ReadsLists(string line, string[] expected)
    {
        var frontmatter = FlatFrontmatterReader.Instance.Read($"---\n{line}\n---\n");

        Assert.IsEmpty(frontmatter.Problems);
        CollectionAssert.AreEqual(expected, frontmatter.Fields["key"].Items!.ToArray());
    }

    [TestMethod]
    public void SkipsBlankAndCommentLines()
    {
        var frontmatter = FlatFrontmatterReader.Instance.Read("---\n\n# a comment\n  # indented\nkey: v\n---\nbody: ignored\n");

        Assert.IsEmpty(frontmatter.Problems);
        CollectionAssert.AreEqual(new[] { "key" }, frontmatter.Fields.Keys.ToArray());
    }

    [TestMethod]
    [DataRow("packaging", "packaging")]
    [DataRow("core # legacy", "\"core # legacy\"")]
    [DataRow("# legacy", "\"# legacy\"")]
    [DataRow("[core]", "\"[core]\"")]
    [DataRow("'core'", "\"'core'\"")]
    [DataRow("\"core\" # \\", null)]
    [DataRow("two\nlines", null)]
    public void WritesAValueItCanReadBackOrNone(string value, string? expected) =>
        Assert.AreEqual(expected, FlatFrontmatterReader.Write(value));
}
