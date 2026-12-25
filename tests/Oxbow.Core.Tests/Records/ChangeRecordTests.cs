using Oxbow.Core.Records;

namespace Oxbow.Core.Tests.Records;

[TestClass]
public sealed class ChangeRecordTests
{
    private const string Path = "changes/physical_clr_types.md";

    [TestMethod]
    public void ReadsEveryField()
    {
        var result = ChangeRecord.Parse(Path, """
            ---
            slug: physical_clr_types
            title: "Physical values (`DataField.PhysicalClrType`) # not a comment"
            kind: code
            status: offered   # fork-only | candidate | offered | accepted | released | declined
            evidence: benchmark
            depends_on: [data_page_v2, bss_int16_columns]
            group: encodings
            upstream: https://github.com/example/upstream/pull/1
            wave: one
            ---

            # body: not read
            """);

        Assert.IsEmpty(result.Problems, string.Join("; ", result.Problems));
        var record = result.Record!;
        Assert.AreEqual("physical_clr_types", record.Slug);
        Assert.AreEqual(Path, record.Path);
        Assert.AreEqual("Physical values (`DataField.PhysicalClrType`) # not a comment", record.Title);
        Assert.AreEqual(ChangeKind.Code, record.Kind);
        Assert.AreEqual(ChangeStatus.Offered, record.Status);
        Assert.AreEqual(ChangeEvidence.Benchmark, record.Evidence);
        CollectionAssert.AreEqual(new[] { "data_page_v2", "bss_int16_columns" }, record.DependsOn.ToArray());
        Assert.AreEqual("encodings", record.Group);
        Assert.AreEqual("https://github.com/example/upstream/pull/1", record.Upstream);
        Assert.AreEqual("one", record.Wave);
    }

    [TestMethod]
    public void OptionalFieldsHaveDefaults()
    {
        var record = ChangeRecord.Parse(Path, Text("")).Record!;

        Assert.AreEqual(ChangeEvidence.FailingTest, record.Evidence);
        Assert.IsEmpty(record.DependsOn);
        Assert.IsNull(record.Group);
        Assert.IsNull(record.Upstream);
        Assert.IsNull(record.Wave);
    }

    [TestMethod]
    public void AnEmptyDependencyListIsNone() =>
        Assert.IsEmpty(ChangeRecord.Parse(Path, Text("depends_on: []")).Record!.DependsOn);

    [TestMethod]
    [DataRow("fork-only", ChangeStatus.ForkOnly)]
    [DataRow("candidate", ChangeStatus.Candidate)]
    [DataRow("offered", ChangeStatus.Offered)]
    [DataRow("accepted", ChangeStatus.Accepted)]
    [DataRow("released", ChangeStatus.Released)]
    [DataRow("declined", ChangeStatus.Declined)]
    public void ReadsEachStatus(string text, ChangeStatus status)
    {
        Assert.AreEqual(status, ChangeRecord.Parse(Path, Text("", status: text)).Record!.Status);
        Assert.AreEqual(text, ChangeRecord.Text(status));
    }

    [TestMethod]
    [DataRow("evidence: hunch", "evidence is 'hunch'")]
    [DataRow("owner: me", "unknown field 'owner'")]
    [DataRow("depends_on: data_page_v2", "depends_on is not a [slug, ...] list")]
    [DataRow("depends_on: [0002]", "depends_on names '0002', which is not a slug")]
    [DataRow("depends_on: [physical_clr_types]", "depends_on names the change itself")]
    [DataRow("depends_on: [a, b", "starts a [a, b] list but does not close it")]
    [DataRow("group: \"unclosed", "unterminated quoted string")]
    [DataRow("title: again", "'title' appears twice")]
    [DataRow("not a field", "is not 'key: value'")]
    [DataRow("", "kind is 'patch'", "fork-only", "patch")]
    [DataRow("", "status is 'proposed-upstream'", "proposed-upstream", "code")]
    public void RefusesABadField(string extra, string problem, string status = "fork-only", string kind = "code")
    {
        var result = ChangeRecord.Parse(Path, Text(extra, status, kind: kind));

        Assert.IsNull(result.Record);
        Assert.IsTrue(result.Problems.Any(p => p.Message.Contains(problem, StringComparison.Ordinal)), Describe(result));
        Assert.IsTrue(result.Problems.All(p => p.Path == Path));
    }

    [TestMethod]
    [DataRow("physical_clr_types", true)]
    [DataRow("data_page_v2", true)]
    [DataRow("two_words", false)]
    [DataRow("four_words_are_many", false)]
    [DataRow("Upper_case_word", false)]
    [DataRow("hyphen-ated_is_wrong", false)]
    [DataRow("0001", false)]
    public void ASlugIsThreeWords(string slug, bool valid)
    {
        Assert.AreEqual(valid, Slug.IsValid(slug));
        var result = ChangeRecord.Parse(Path, Text("", slug: slug));
        Assert.AreEqual(valid, result.Problems.All(p => !p.Message.StartsWith("slug ", StringComparison.Ordinal)), Describe(result));
    }

    [TestMethod]
    [DataRow("slug")]
    [DataRow("title")]
    [DataRow("status")]
    [DataRow("kind")]
    public void RefusesARecordWithoutARequiredField(string field)
    {
        var text = string.Join('\n', Text("").Split('\n').Where(line => !line.StartsWith(field + ":", StringComparison.Ordinal)));

        var result = ChangeRecord.Parse(Path, text);

        Assert.IsTrue(result.Problems.Any(p => p.Message == "no " + field), Describe(result));
    }

    [TestMethod]
    [DataRow("# no frontmatter", "no frontmatter")]
    [DataRow("---\nslug: physical_clr_types\n", "no closing '---' line")]
    public void RefusesAFileWithoutFrontmatter(string text, string problem)
    {
        var result = ChangeRecord.Parse(Path, text);

        Assert.IsTrue(result.Problems.Any(p => p.Message.Contains(problem, StringComparison.Ordinal)), Describe(result));
    }

    [TestMethod]
    public void ReportsEveryProblemAtOnce()
    {
        var result = ChangeRecord.Parse(Path, "---\nslug: x\nkind: patch\n---\n");

        Assert.IsGreaterThanOrEqualTo(4, result.Problems.Count, Describe(result));
    }

    [TestMethod]
    public void ReadsWindowsLineEndings() =>
        Assert.IsNotNull(ChangeRecord.Parse(Path, Text("").ReplaceLineEndings("\r\n")).Record);

    private static string Text(string extra, string status = "fork-only", string slug = "physical_clr_types", string kind = "code") =>
        $"---\nslug: {slug}\ntitle: \"T\"\nkind: {kind}\nstatus: {status}\n{extra}\n---\n";

    private static string Describe(RecordResult result) => string.Join("; ", result.Problems);

    [TestMethod]
    [DataRow("group")]
    [DataRow("upstream")]
    [DataRow("wave")]
    public void AListWhereOneValueBelongsIsAProblem(string field)
    {
        var result = ChangeRecord.Parse(Path, $"---\nslug: physical_clr_types\ntitle: T\nkind: code\nstatus: fork-only\n{field}: [encodings]\n---\n");

        Assert.AreEqual($"{field} is a list, not one value", result.Problems.Single().Message);
    }
}
