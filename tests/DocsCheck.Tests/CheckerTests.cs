namespace DocsCheck.Tests;

[TestClass]
public sealed class CheckerTests
{
    private const string Decision = """
        ---
        type: decision
        title: "Example"
        description: "An example decision."
        status: stable
        tags: [decision, oxbow]
        decided:
          by: human:rtkelly13
          at: 2026-11-03
        sources:
          - resource: https://example.org
            title: Example
        generated:
          by: claude-opus-5.5
          at: 2026-11-03
        ---

        # Example

        ## Second heading

        See [the index](index.md) and [below](#second-heading).
        """;

    private const string Index = """
        ---
        type: index
        title: "Docs"
        description: "The index."
        status: stable
        tags: [index]
        generated:
          by: claude-opus-5.5
          at: 2026-11-03
        ---

        # Docs
        """;

    private static string Rules => AppContext.BaseDirectory;

    private string _root = "";

    [TestInitialize]
    public void CreateRepository()
    {
        _root = Path.Combine(AppContext.BaseDirectory, "fixtures", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(_root, "docs"));
        Write("docs/index.md", Index);
    }

    [TestCleanup]
    public void DeleteRepository() => Directory.Delete(_root, recursive: true);

    [TestMethod]
    public void AValidDocumentHasNoFindings()
    {
        Write("docs/0001-example.md", Decision);

        Assert.IsEmpty(Checker.Check(_root, Rules));
    }

    [TestMethod]
    public void AnUnknownTagIsReportedOnItsLine()
    {
        Write("docs/0001-example.md", Decision.Replace("[decision, oxbow]", "[decision, nonsense]", StringComparison.Ordinal));

        var finding = Single();
        Assert.AreEqual(6, finding.Line);
        Assert.Contains("'nonsense'", finding.Message);
    }

    [TestMethod]
    public void AnUnknownTypeIsReported()
    {
        Write("docs/0001-example.md", Decision.Replace("type: decision", "type: memo", StringComparison.Ordinal));

        Assert.Contains("Unknown type 'memo'", Single().Message);
    }

    [TestMethod]
    public void ADecisionNeedsWhoDecided()
    {
        Write("docs/0001-example.md", Decision.Replace("decided:\n  by: human:rtkelly13\n  at: 2026-11-03\n", "", StringComparison.Ordinal));

        Assert.Contains("decided", Single().Message);
    }

    [TestMethod]
    public void AnAgentCannotDecide()
    {
        Write("docs/0001-example.md", Decision.Replace("by: human:rtkelly13", "by: claude-opus-5.5", StringComparison.Ordinal));

        Assert.AreEqual(8, Single().Line);
    }

    [TestMethod]
    public void AFieldTheTypeDoesNotHaveIsReported()
    {
        Write("docs/0001-example.md", Decision.Replace("status: stable", "status: stable\nowner: someone", StringComparison.Ordinal));

        var finding = Single();
        Assert.AreEqual(6, finding.Line);
        Assert.Contains("'owner'", finding.Message);
    }

    [TestMethod]
    public void ANestedFieldIsReportedAlongsideOtherProblems()
    {
        Write("docs/0001-example.md", Decision
            .Replace("status: stable", "status: superseded", StringComparison.Ordinal)
            .Replace("  at: 2026-11-03\nsources", "  at: 2026-11-03\n  colour: red\nsources", StringComparison.Ordinal));

        var messages = Checker.Check(_root, Rules).Select(finding => finding.Message).ToList();

        Assert.AreEqual(2, messages.Count);
        Assert.IsTrue(messages.Any(message => message.Contains("'decided/colour'", StringComparison.Ordinal)));
    }

    [TestMethod]
    public void AStatusOutsideOkfIsReported()
    {
        Write("docs/0001-example.md", Decision.Replace("status: stable", "status: superseded", StringComparison.Ordinal));

        Assert.AreEqual(5, Single().Line);
    }

    [TestMethod]
    public void ADocumentWithoutFrontmatterIsReported()
    {
        Write("docs/notes.md", "# Notes\n");

        Assert.Contains("no YAML frontmatter", Single().Message);
    }

    [TestMethod]
    public void ABrokenLinkIsReportedOnItsLine()
    {
        Write("docs/0001-example.md", Decision.Replace("(index.md)", "(missing.md)", StringComparison.Ordinal));

        var finding = Single();
        Assert.AreEqual(22, finding.Line);
        Assert.Contains("missing.md", finding.Message);
    }

    [TestMethod]
    public void ABrokenAnchorIsReported()
    {
        Write("docs/0001-example.md", Decision.Replace("(#second-heading)", "(#third-heading)", StringComparison.Ordinal));

        Assert.Contains("#third-heading", Single().Message);
    }

    [TestMethod]
    public void ALinkOutsideTheRepositoryIsReported()
    {
        Write("README.md", "[up](../../elsewhere.md)\n");

        Assert.Contains("outside the repository", Single().Message);
    }

    [TestMethod]
    public void LinksInCodeAndExternalLinksAreNotChecked()
    {
        Write("README.md", "See <https://example.org> and [docs](docs/index.md#docs).\n\n```md\n[x](missing.md)\n```\n\n`[y](missing.md)`\n");

        Assert.IsEmpty(Checker.Check(_root, Rules));
    }

    [TestMethod]
    [DataRow("Strategy packs", "strategy-packs")]
    [DataRow("🛑 Repository Conventions & Workflow Policy", "-repository-conventions--workflow-policy")]
    [DataRow("`oxbow rebaseline`", "oxbow-rebaseline")]
    [DataRow("Status: draft, stable", "status-draft-stable")]
    public void SlugsMatchGitHub(string heading, string slug) => Assert.AreEqual(slug, LinkCheck.Slug(heading));

    [TestMethod]
    public void RepeatedHeadingsAreNumbered()
    {
        Write("docs/page.md", "# A\n\n## Notes\n\n## Notes\n");

        var anchors = LinkCheck.Anchors(Path.Combine(_root, "docs/page.md")).Order(StringComparer.Ordinal);

        Assert.AreEqual("a notes notes-1", string.Join(' ', anchors));
    }

    [TestMethod]
    public void EveryTypeHasASchemaAndEverySchemaATypeInTheVocabulary()
    {
        var vocabulary = Vocabulary.Load(Path.Combine(Rules, "vocabulary.json"));
        var schemas = Directory.EnumerateFiles(Path.Combine(Rules, "schemas"), "*.schema.json")
            .Select(file => Path.GetFileName(file)[..^".schema.json".Length])
            .Where(name => name != "common");

        CollectionAssert.AreEquivalent(vocabulary.Types.ToArray(), schemas.ToArray());
    }

    [TestMethod]
    public void TheRepositoryDocumentsPass()
    {
        var root = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(root, "Oxbow.slnx")))
        {
            root = Path.GetDirectoryName(root) ?? throw new InvalidOperationException("Oxbow.slnx not found.");
        }

        var findings = Checker.Check(root, Rules);

        Assert.IsEmpty(findings, string.Join('\n', findings));
    }

    private Finding Single()
    {
        var findings = Checker.Check(_root, Rules);
        Assert.HasCount(1, findings, string.Join('\n', findings));
        return findings[0];
    }

    private void Write(string path, string content)
    {
        var full = Path.Combine(_root, path);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        File.WriteAllText(full, content.ReplaceLineEndings("\n"));
    }
}
