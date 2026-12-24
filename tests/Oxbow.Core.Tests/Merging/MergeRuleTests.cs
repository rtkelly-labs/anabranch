using Oxbow.Core.Merging;

namespace Oxbow.Core.Tests.Merging;

[TestClass]
public sealed class MergeRuleTests
{
    [TestMethod]
    public void ARuleRoundTrips()
    {
        var rule = MergeRule.Parse("eng/lake/strip-members.json=keyed-lines:values=sha256,note");

        Assert.AreEqual("eng/lake/strip-members.json", rule.Path);
        Assert.AreEqual("keyed-lines:values=note,sha256", rule.Strategy);
        Assert.AreEqual(rule.ToString(), MergeRule.Parse(rule.ToString()).ToString());
    }

    [TestMethod]
    [DataRow("strip-members.json")]
    [DataRow("=keyed-lines:values=sha256")]
    [DataRow("/abs.json=keyed-lines:values=sha256")]
    [DataRow("a\\b.json=keyed-lines:values=sha256")]
    [DataRow("a.json=lines")]
    [DataRow("a.json=keyed-lines:values=")]
    public void AMalformedRuleIsRefused(string text) =>
        Assert.ThrowsExactly<FormatException>(() => MergeRule.Parse(text));
}
