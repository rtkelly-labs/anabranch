using System.Reflection;

namespace Oxbow.Toml.Tests;

/// <summary>Decision 21: root namespaces match the package IDs.</summary>
[TestClass]
public sealed class NamespaceTests
{
    [TestMethod]
    public void EveryTypeIsInTheRootNamespace()
    {
        var assembly = Assembly.Load("Oxbow.Toml");

        Assert.AreEqual("Oxbow.Toml", assembly.GetName().Name);
        var outside = assembly.GetTypes()
            .Where(t => !t.IsDefined(typeof(System.Runtime.CompilerServices.CompilerGeneratedAttribute)))
            .Where(t => t.Namespace is not { } ns || (ns != "Oxbow.Toml" && !ns.StartsWith("Oxbow.Toml.", StringComparison.Ordinal)))
            .Select(t => t.FullName)
            .ToList();
        Assert.IsEmpty(outside, string.Join(", ", outside));
    }
}
