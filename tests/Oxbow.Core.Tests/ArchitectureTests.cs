using ArchUnitNET.Domain;
using ArchUnitNET.Loader;
using ArchUnitNET.MSTestV4;
using static ArchUnitNET.Fluent.ArchRuleDefinition;
using static ArchUnitNET.Fluent.Slices.SliceRuleDefinition;

namespace Oxbow.Core.Tests;

/// <summary>
/// The shape of Oxbow.Core: no namespace takes part in a cycle, and every namespace has a role. A leaf references
/// no other namespace here; domain references only the leaf; adapters reference domain; features reference both.
/// </summary>
[TestClass]
public sealed class ArchitectureTests
{
    public enum Role
    {
        Leaf,
        Domain,
        Adapter,
        Feature,
    }

    /// <summary>The role map. A new namespace is added here, in the pull request that adds it.</summary>
    private static readonly Dictionary<string, Role> Roles = new(StringComparer.Ordinal)
    {
        ["Oxbow.Core"] = Role.Leaf,
        ["Oxbow.Core.Records"] = Role.Domain,
        ["Oxbow.Core.Stack"] = Role.Domain,
        ["Oxbow.Core.Git"] = Role.Adapter,
        ["Oxbow.Core.Folding"] = Role.Feature,
        ["Oxbow.Core.Merging"] = Role.Feature,
        ["Oxbow.Core.Adoption"] = Role.Feature,
        ["Oxbow.Core.Ordering"] = Role.Feature,
        ["Oxbow.Core.Proving"] = Role.Feature,
    };

    private static readonly System.Reflection.Assembly Core = System.Reflection.Assembly.Load("Oxbow.Core");

    private static readonly Architecture Architecture = new ArchLoader().LoadAssemblies(Core).Build();

    [TestMethod]
    public void NoNamespaceIsPartOfACycle() =>
        Slices().Matching("Oxbow.Core.(*)..").Should().BeFreeOfCycles().Check(Architecture);

    [TestMethod]
    public void EveryNamespaceHasARole()
    {
        var unmapped = Namespaces().Where(ns => !Roles.ContainsKey(ns)).ToList();

        Assert.IsEmpty(unmapped, $"Give these a role in {nameof(Roles)}: {string.Join(", ", unmapped)}");
    }

    [TestMethod]
    [DataRow(Role.Leaf, new[] { Role.Domain, Role.Adapter, Role.Feature })]
    [DataRow(Role.Domain, new[] { Role.Adapter, Role.Feature })]
    [DataRow(Role.Adapter, new[] { Role.Feature })]
    public void ARoleReferencesNothingAboveIt(Role role, Role[] above)
    {
        var lower = InRole(role);
        var higher = above.SelectMany(InRole).ToArray();

        foreach (var ns in lower)
        {
            foreach (var other in higher)
            {
                Types().That().ResideInNamespace(ns)
                    .Should().NotDependOnAny(Types().That().ResideInNamespace(other))
                    .Because($"{ns} is {role} and {other} is above it")
                    .WithoutRequiringPositiveResults()
                    .Check(Architecture);
            }
        }
    }

    private static string[] InRole(Role role) =>
        [.. Roles.Where(entry => entry.Value == role).Select(entry => entry.Key)];

    private static List<string> Namespaces() =>
        [.. Core.GetTypes()
            .Where(t => !t.IsDefined(typeof(System.Runtime.CompilerServices.CompilerGeneratedAttribute), inherit: false))
            .Select(t => t.Namespace)
            .OfType<string>()
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)];
}
