using Oxbow.Core.Stack;

namespace Oxbow.Core.Tests.Stack;

/// <summary>
/// Tree equality. Every other test compares trees for equality, so none would notice an <c>Equals</c> that says yes
/// too often; these say when two trees differ.
/// </summary>
[TestClass]
public sealed class TreeTests
{
    [TestMethod]
    public void TreesWithDifferentContentAreNotEqual() =>
        Assert.AreNotEqual(Tree.Empty.With("a.cs", "v1"), Tree.Empty.With("a.cs", "v2"));

    [TestMethod]
    public void TreesWithDifferentFilesAreNotEqual() =>
        Assert.AreNotEqual(Tree.Empty.With("a.cs", "v1"), Tree.Empty.With("a.cs", "v1").With("b.cs", "v1"));

    [TestMethod]
    public void ATreeIsNotEqualToNull() => Assert.IsFalse(Tree.Empty.Equals(null));

    [TestMethod]
    public void TreesBuiltInEitherOrderAreEqualWithEqualHashCodes()
    {
        var one = Tree.Empty.With("a.cs", "v1").With("b.cs", "v2");
        var other = Tree.Empty.With("b.cs", "v2").With("a.cs", "v1");

        Assert.AreEqual(one, other);
        Assert.AreEqual(one.GetHashCode(), other.GetHashCode());
    }
}
