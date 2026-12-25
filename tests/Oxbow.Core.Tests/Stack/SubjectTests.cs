using Oxbow.Core.Stack;

namespace Oxbow.Core.Tests.Stack;

[TestClass]
public sealed class SubjectTests
{
    [TestMethod]
    public void ReadsAChange() =>
        Assert.AreEqual(new ChangeSubject("data_page_v2", "Data pages: v2"), Subject.Parse("fork", "fork(data_page_v2): Data pages: v2"));

    [TestMethod]
    [DataRow("fixup! fork(data_page_v2): Data pages")]
    [DataRow("squash! fork(data_page_v2): Data pages")]
    [DataRow("amend! fork(data_page_v2): Data pages")]
    [DataRow("fixup! fixup! fork(data_page_v2): Data pages")]
    public void ReadsAFixup(string text) =>
        Assert.AreEqual(new FixupSubject("data_page_v2"), Subject.Parse("fork", text));

    [TestMethod]
    [DataRow("fork(data_page_v2):Data pages")]
    [DataRow("fork(data_page_v2):  Data pages")]
    [DataRow("fork(data_page_v2): ")]
    [DataRow("fork(0002): Data pages")]
    [DataRow("fork(two_words): Data pages")]
    [DataRow("lake(data_page_v2): another prefix")]
    [DataRow("forks(data_page_v2): a longer prefix")]
    [DataRow("fixup!fork(data_page_v2): no space")]
    [DataRow("Merge branch 'main'")]
    [DataRow("")]
    public void AnythingElseIsOther(string text) =>
        Assert.IsInstanceOfType<OtherSubject>(Subject.Parse("fork", text));
}
