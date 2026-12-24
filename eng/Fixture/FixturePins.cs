using System.Text.Json;

namespace Oxbow.Fixture;

/// <summary>One fixture branch as <c>fixture.json</c> pins it, and what Oxbow must say about it.</summary>
/// <param name="Name">The branch.</param>
/// <param name="Commit">Its commit, which never changes.</param>
/// <param name="About">What the branch is, in a sentence.</param>
/// <param name="Check">The exit code of <c>oxbow check</c> on it; null for a branch that is not a stack.</param>
/// <param name="Findings">The codes of what <c>check</c> finds on it, problems and notices, sorted.</param>
/// <param name="Fold">The exit code of <c>oxbow fold</c> on it, with the fork's merge rule; null when not pinned.</param>
/// <param name="Order">The exit code of <c>oxbow order</c> on it; null when not pinned.</param>
public sealed record FixtureBranch(string Name, string Commit, string About, int? Check, IReadOnlyList<string> Findings, int? Fold, int? Order);

/// <summary><c>fixture.json</c>: the fixture's branches, their commits, and what is expected of each.</summary>
public sealed record FixturePins(IReadOnlyList<FixtureBranch> Branches)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static FixturePins Load() =>
        JsonSerializer.Deserialize<FixturePins>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixture.json")), Json)
        ?? throw new JsonException("fixture.json is empty");

    public FixtureBranch Branch(string name) =>
        Branches.FirstOrDefault(branch => branch.Name == name) ?? throw new KeyNotFoundException($"fixture.json has no branch {name}");
}
