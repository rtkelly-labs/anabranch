using Reqnroll;

namespace Oxbow.Tests.Steps;

/// <summary>
/// A numbered stack, as Lake.Stack keeps one: each change is a commit <c>lake(NNNN): title</c> that adds
/// <c>docs/changes/NNNN-title.md</c> and a file of its own.
/// </summary>
[Binding]
public sealed class NumberedStackSteps(ScenarioRepository repo)
{
    [Given("the numbered change {int} {string}")]
    public void GivenTheNumberedChange(int number, string title) => Change(number, title, "");

    [Given("the numbered change {int} {string} that depends on {int}")]
    public void GivenTheNumberedChangeThatDependsOn(int number, string title, int dependency) =>
        Change(number, title, $"depends_on: [{dependency:D4}]\n");

    [Given("the numbered change {int} {string} with the field {string}")]
    public void GivenTheNumberedChangeWithTheField(int number, string title, string field) => Change(number, title, field + "\n");

    [Given("a fixup of the numbered change {int} {string}")]
    public void GivenAFixupOf(int number, string title)
    {
        repo.Write($"src/{Name(title)}.txt", $"{title}, fixed\n");
        repo.Commit($"fixup! lake({number:D4}): {title}");
    }

    [Given("the map")]
    public void GivenTheMap(DataTable table) =>
        File.WriteAllText(
            Path.Combine(repo.Directory, "map.tsv"),
            string.Concat(table.Rows.Select(row => $"{row["number"]}\t{row["slug"]}\t{row["group"]}\n")));

    [Then("the record {string} is at the head")]
    public void ThenTheRecordIsAtTheHead(string path) =>
        Assert.AreEqual("blob", repo.Git("cat-file", "-t", "HEAD:" + path));

    [Then("there are no numbered records at the head")]
    public void ThenThereAreNoNumberedRecords() =>
        Assert.AreEqual("", repo.Git("ls-tree", "--name-only", "HEAD", "docs/changes/"));

    [Then("only records differ from the backup")]
    public void ThenOnlyRecordsDiffer()
    {
        var backup = repo.Git("for-each-ref", "--format=%(objectname)", "refs/oxbow/backup/");
        var paths = repo.Git("diff", "--name-only", backup, "HEAD").Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.IsNotEmpty(paths);
        Assert.IsTrue(paths.All(path => path.StartsWith("docs/changes/", StringComparison.Ordinal) || path.StartsWith("changes/", StringComparison.Ordinal)), string.Join(", ", paths));
    }

    [Then("the commits keep their authors and dates")]
    public void ThenTheCommitsKeepTheirAuthorsAndDates()
    {
        var backup = repo.Git("for-each-ref", "--format=%(objectname)", "refs/oxbow/backup/");
        Assert.AreEqual(
            repo.Git("log", "--format=%an %ae %ad %cn %ce %cd", "--date=raw", "upstream.." + backup),
            repo.Git("log", "--format=%an %ae %ad %cn %ce %cd", "--date=raw", "upstream..HEAD"));
    }

    [Then("the record {string} has the line {string}")]
    public void ThenTheRecordHasTheLine(string path, string line) =>
        Assert.Contains(line, repo.Git("show", "HEAD:" + path).Split('\n'));

    private void Change(int number, string title, string fields)
    {
        repo.Write(
            $"docs/changes/{number:D4}-{Name(title)}.md",
            $"---\ntitle: \"{title}\"\nstatus: fork-only\nkind: code\n{fields}---\n\n# {title}\n");
        repo.Write($"src/{Name(title)}.txt", title + "\n");
        repo.Commit($"lake({number:D4}): {title}");
    }

    private static string Name(string title) => title.Replace(' ', '-');
}
