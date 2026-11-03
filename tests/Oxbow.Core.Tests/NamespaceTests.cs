using System.Reflection;

namespace Oxbow.Core.Tests;

/// <summary>Decision 21: root namespaces match the package IDs.</summary>
[TestClass]
public sealed class NamespaceTests
{
    [TestMethod]
    public void EveryTypeIsInTheRootNamespace()
    {
        var assembly = Assembly.Load("Oxbow.Core");

        Assert.AreEqual("Oxbow.Core", assembly.GetName().Name);
        var outside = assembly.GetTypes()
            .Where(t => !t.IsDefined(typeof(System.Runtime.CompilerServices.CompilerGeneratedAttribute)))
            .Where(t => t.Namespace is not { } ns || (ns != "Oxbow.Core" && !ns.StartsWith("Oxbow.Core.", StringComparison.Ordinal)))
            .Select(t => t.FullName)
            .ToList();
        Assert.IsEmpty(outside, string.Join(", ", outside));
    }
}
