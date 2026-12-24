using Oxbow.Core.Folding;

namespace Oxbow.Core.Tests.Folding;

[TestClass]
public sealed class FoldPlanTests
{
    private static string Todo(params string[] subjects) =>
        string.Join(" | ", FoldPlan.Todo([.. subjects.Select((subject, index) => (Sha(index), subject))]));

    // Hashes no subject below can be taken for: c0, c1, ... padded to forty characters.
    private static string Sha(int index) => $"c{index}".PadRight(40, 'f');

    private static string S(int index) => Sha(index);

    [TestMethod]
    public void AStackWithoutFixupsIsPickedAsItIs() =>
        Assert.AreEqual($"pick {S(0)} | pick {S(1)}", Todo("lake(a_b_c): one", "lake(d_e_f): two"));

    [TestMethod]
    public void AFixupFollowsTheCommitItNames() =>
        Assert.AreEqual(
            $"pick {S(0)} | fixup {S(2)} | pick {S(1)}",
            Todo("lake(a_b_c): one", "lake(d_e_f): two", "fixup! lake(a_b_c): one"));

    [TestMethod]
    public void SquashAndAmendKeepTheirSteps() =>
        Assert.AreEqual(
            $"pick {S(0)} | squash {S(1)} | fixup -C {S(2)}",
            Todo("lake(a_b_c): one", "squash! lake(a_b_c): one", "amend! lake(a_b_c): one"));

    [TestMethod]
    public void ASquashMergedFixupNamesItsChangeDespiteThePullRequestNumber() =>
        Assert.AreEqual(
            $"pick {S(0)} | fixup {S(2)} | pick {S(1)}",
            Todo("lake(a_b_c): one", "lake(d_e_f): two", "fixup! lake(a_b_c): one (#14)"));

    [TestMethod]
    public void ASquashMergedChangeIsNamedWithoutItsPullRequestNumber() =>
        Assert.AreEqual(
            $"pick {S(0)} | fixup {S(1)}",
            Todo("lake(a_b_c): one (#9)", "fixup! lake(a_b_c): one (#14)"));

    [TestMethod]
    public void AFixupOfAFixupGoesWhereThatFixupWent() =>
        Assert.AreEqual(
            $"pick {S(0)} | fixup {S(2)} | fixup {S(3)} | pick {S(1)}",
            Todo("lake(a_b_c): one", "lake(d_e_f): two", "fixup! lake(a_b_c): one", "fixup! fixup! lake(a_b_c): one"));

    [TestMethod]
    public void AFixupThatNamesNoEarlierCommitStaysWhereItIs() =>
        Assert.AreEqual(
            $"pick {S(0)} | pick {S(1)} | pick {S(2)}",
            Todo("fixup! lake(d_e_f): two", "lake(a_b_c): one", "lake(d_e_f): two"));

    [TestMethod]
    public void AFixupMayNameACommitByTheStartOfItsSubjectOrItsHash() =>
        Assert.AreEqual(
            $"pick {S(0)} | fixup {S(2)} | pick {S(1)} | fixup {S(3)}",
            Todo("lake(a_b_c): one long title", "lake(d_e_f): two", "fixup! lake(a_b_c): one", "fixup! c1fffff"));

    [TestMethod]
    [DataRow("lake(a_b_c): one (#14)", "lake(a_b_c): one")]
    [DataRow("lake(a_b_c): one (#x)", "lake(a_b_c): one (#x)")]
    [DataRow("lake(a_b_c): one (#)", "lake(a_b_c): one (#)")]
    [DataRow("lake(a_b_c): one (see #14)", "lake(a_b_c): one (see #14)")]
    [DataRow("lake(a_b_c): one", "lake(a_b_c): one")]
    public void OnlyATrailingPullRequestNumberIsLeftOut(string subject, string expected) =>
        Assert.AreEqual(expected, FoldPlan.WithoutPullRequest(subject));

    [TestMethod]
    [DataRow("c1ff", true)]
    [DataRow("c1f", false)]
    public void AShortHashNamesItsCommitFromFourDigits(string hash, bool folds) =>
        Assert.AreEqual(
            folds ? $"pick {S(0)} | pick {S(1)} | fixup {S(2)}" : $"pick {S(0)} | pick {S(1)} | pick {S(2)}",
            Todo("lake(a_b_c): one", "lake(d_e_f): two", "fixup! " + hash));

    [TestMethod]
    public void AHashThatFitsTwoCommitsNamesNeither()
    {
        (string, string)[] commits = [("abcd1", "lake(a_b_c): one"), ("abcd2", "lake(d_e_f): two"), ("ffff3", "fixup! abcd")];

        CollectionAssert.AreEqual(new[] { "pick abcd1", "pick abcd2", "pick ffff3" }, FoldPlan.Todo(commits).ToArray());
    }
}
