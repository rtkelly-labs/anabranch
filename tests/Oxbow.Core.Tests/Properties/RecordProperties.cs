using CsCheck;
using Oxbow.Core.Adoption;
using Oxbow.Core.Records;

namespace Oxbow.Core.Tests.Properties;

/// <summary>Records: what is written is what is read, and adoption never touches a body.</summary>
[TestClass]
public sealed class RecordProperties
{
    private static readonly Gen<string> Newline = Gen.Bool.Select(crlf => crlf ? "\r\n" : "\n");

    [TestMethod]
    public void ARecordReadsBackAsItWasWritten() =>
        Gen.Select(Generators.Slug, Generators.Title, Gen.Int[0, 1], Gen.Int[0, 2], Generators.Slug.Array[0, 3], Newline)
            .Sample((slug, title, kind, status, needs, newline) =>
            {
                var kinds = new[] { ChangeKind.Code, ChangeKind.Addition };
                var statuses = new[] { ChangeStatus.ForkOnly, ChangeStatus.Offered, ChangeStatus.Released };
                var quoted = title.Replace("\"", "", StringComparison.Ordinal);

                // A record that names itself is refused, so it is not one that reads back.
                needs = [.. needs.Where(need => need != slug)];
                var text = string.Join(newline, [
                    "---",
                    $"slug: {slug}",
                    $"title: \"{quoted}\"",
                    $"kind: {ChangeRecord.Text(kinds[kind])}",
                    $"status: {ChangeRecord.Text(statuses[status])}",
                    $"depends_on: [{string.Join(", ", needs)}]",
                    "---",
                    "",
                    "Body.",
                    ""]);

                var (record, problems) = ChangeRecord.Parse($"changes/{slug}.md", text);

                Assert.IsEmpty(problems, text);
                Assert.AreEqual(slug, record!.Slug);
                Assert.AreEqual(quoted, record.Title);
                Assert.AreEqual(kinds[kind], record.Kind);
                Assert.AreEqual(statuses[status], record.Status);
                CollectionAssert.AreEqual(needs, record.DependsOn.ToArray());
            });

    [TestMethod]
    public void AnyTextIsARecordOrAProblemAndNeverThrows() =>
        Generators.AnyText.Sample(text =>
        {
            var (record, problems) = ChangeRecord.Parse("changes/a_b_c.md", text);
            Assert.IsTrue(record is not null || problems.Count > 0);
        });

    [TestMethod]
    public void AnyFrontmatterIsReadOrRefusedAndNeverThrows() =>
        Generators.AnyText.Sample(text =>
            Assert.IsNotNull(FlatFrontmatterReader.Instance.Read("---\n" + text + "\n---\n")));

    [TestMethod]
    public void AdoptionKeepsARecordsBodyByteForByte() =>
        Gen.Select(Generators.Title, Generators.AnyText, Newline).Sample((title, body, newline) =>
        {
            var map = AdoptionMap.Parse("0001\tone_two_three\tGroup\n").Map!;
            var quoted = title.Replace("\"", "", StringComparison.Ordinal);
            var head = string.Join(newline, ["---", $"title: \"{quoted}\"", "kind: code", "status: fork-only", "---"]);
            var rest = newline + body;

            var converted = RecordConversion.Convert("docs/changes/0001-x.md", head + rest, map.Find(1)!, map).Text;

            Assert.EndsWith("---" + rest, converted, "the body, with its own line endings and final newline or none");
            Assert.StartsWith("---" + newline + "slug: one_two_three" + newline, converted);
            var (record, problems) = ChangeRecord.Parse("changes/one_two_three.md", converted);
            Assert.IsEmpty(problems);
            Assert.AreEqual("Group", record!.Group);
        });
}
