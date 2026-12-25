using System.Text.Json;
using System.Text.RegularExpressions;

namespace Oxbow.Tests.Conventions;

/// <summary>
/// Rules about the tests themselves, checked against the source tree: every command is described by a feature
/// that includes a failure, exit codes have names, and every negative case in <c>tests/negative-cases.json</c> is
/// proven by something that exists.
/// </summary>
[TestClass]
public sealed partial class GuardrailTests
{
    private static readonly string Root = FindRoot();

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static IEnumerable<object[]> Commands =>
        Directory.EnumerateDirectories(Path.Combine(Root, "src", "Oxbow", "Commands")).Select(directory => new object[] { Path.GetFileName(directory) });

    [TestMethod]
    [DynamicData(nameof(Commands))]
    public void ACommandHasAFeatureThatIncludesAFailure(string command)
    {
        var feature = Path.Combine(Root, "tests", "Oxbow.Tests", "Features", command + ".feature");
        Assert.IsTrue(File.Exists(feature), $"src/Oxbow/Commands/{command} has no tests/Oxbow.Tests/Features/{command}.feature");
        Assert.IsTrue(FailingExit().IsMatch(File.ReadAllText(feature)), $"{command}.feature has no scenario that ends with an exit code other than 0");
    }

    [TestMethod]
    public void CommandsReturnNamedExitCodes()
    {
        // The merge driver answers git, which reads its own numbers.
        var literals = Directory.EnumerateFiles(Path.Combine(Root, "src", "Oxbow", "Commands"), "*.cs", SearchOption.AllDirectories)
            .Where(file => Path.GetFileName(file) is not ("ExitCode.cs" or "MergeDriverCommand.cs"))
            .SelectMany(file => File.ReadLines(file).Select((line, index) => (file, line, index)))
            .Where(entry => NumericReturn().IsMatch(entry.line))
            .Select(entry => $"{Path.GetRelativePath(Root, entry.file)}:{entry.index + 1}: {entry.line.Trim()}")
            .ToList();
        Assert.IsEmpty(literals, "return ExitCode.<name>, not a number:\n" + string.Join('\n', literals));
    }

    [TestMethod]
    public void EveryNegativeCaseIsProvenBySomethingThatExists()
    {
        var catalogue = JsonSerializer.Deserialize<Catalogue>(File.ReadAllText(Path.Combine(Root, "tests", "negative-cases.json")), Json)!;
        var missing = new List<string>();
        foreach (var entry in catalogue.Cases)
        {
            Assert.IsFalse(string.IsNullOrWhiteSpace(entry.Expect), $"'{entry.Case}' says what is expected");
            Assert.IsNotEmpty(entry.ProvenBy, $"'{entry.Case}' is proven by something");
            missing.AddRange(entry.ProvenBy.Where(proof => !Exists(proof)).Select(proof => $"'{entry.Case}': {proof}"));
        }

        Assert.IsEmpty(missing, "These proofs are not there:\n" + string.Join('\n', missing));
        Assert.AreEqual(catalogue.Cases.Count, catalogue.Cases.Select(entry => entry.Case).Distinct(StringComparer.Ordinal).Count(), "a case is listed once");
    }

    [TestMethod]
    public void EveryFixtureBranchThatIsBrokenIsANegativeCase()
    {
        var catalogue = File.ReadAllText(Path.Combine(Root, "tests", "negative-cases.json"));
        using var fixture = JsonDocument.Parse(File.ReadAllText(Path.Combine(Root, "eng", "Fixture", "fixture.json")));
        var unlisted = fixture.RootElement.GetProperty("branches").EnumerateArray()
            .Select(branch => branch.GetProperty("name").GetString()!)
            .Where(name => name.StartsWith("fixture/broken/", StringComparison.Ordinal) || name.StartsWith("fixture/stops/", StringComparison.Ordinal))
            .Where(name => !catalogue.Contains($"\"fixture:{name}\"", StringComparison.Ordinal))
            .ToList();
        Assert.IsEmpty(unlisted, "tests/negative-cases.json does not cite: " + string.Join(", ", unlisted));
    }

    // feature:<file>:<scenario>, fixture:<branch>, simulation:<an invariant's words>, fuzz:<target>, test:<file>:<method>.
    private static bool Exists(string proof)
    {
        var parts = proof.Split(':', 3);
        return parts[0] switch
        {
            "feature" when parts.Length == 3 => Has(Path.Combine("tests", "Oxbow.Tests", "Features", parts[1]), "Scenario: " + parts[2] + "\n", "Scenario Outline: " + parts[2] + "\n"),
            "fixture" => Has(Path.Combine("eng", "Fixture", "fixture.json"), $"\"name\": \"{proof[8..]}\""),
            "simulation" => Has(Path.Combine("tests", "Oxbow.Simulation.Tests", "ForkLife.cs"), $"\"{proof[11..]}\""),
            "fuzz" => Has(Path.Combine("tests", "Oxbow.Core.Tests", "Fuzz", "FuzzTests.cs"), $"[\"{parts[1]}\"] = "),
            "test" when parts.Length == 3 => Has(parts[1], $"public void {parts[2]}("),
            _ => false,
        };
    }

    private static bool Has(string file, params string[] texts)
    {
        var path = Path.Combine(Root, file);
        if (!File.Exists(path))
        {
            return false;
        }

        var text = File.ReadAllText(path).Replace("\r\n", "\n", StringComparison.Ordinal);
        return texts.Any(wanted => text.Contains(wanted, StringComparison.Ordinal));
    }

    private static string FindRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Oxbow.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("Oxbow.slnx is not above the tests");
    }

    [GeneratedRegex(@"Then the exit code is [1-9]")]
    private static partial Regex FailingExit();

    [GeneratedRegex(@"\breturn \d+;")]
    private static partial Regex NumericReturn();

#pragma warning disable CA1812 // Made by the JSON reader.
    private sealed record Catalogue(IReadOnlyList<NegativeCase> Cases);

    private sealed record NegativeCase(string Case, string Expect, IReadOnlyList<string> ProvenBy);
#pragma warning restore CA1812
}
