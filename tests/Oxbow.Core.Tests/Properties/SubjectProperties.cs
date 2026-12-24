using CsCheck;
using Oxbow.Core.Adoption;
using Oxbow.Core.Folding;
using Oxbow.Core.Stack;

namespace Oxbow.Core.Tests.Properties;

/// <summary>Subjects: what names a change, what a fixup names, and what a fold does with them.</summary>
[TestClass]
public sealed class SubjectProperties
{
    private static readonly Gen<string> Verbs = Gen.Int[0, 2].Select(verb => new[] { "fixup! ", "squash! ", "amend! " }[verb]).Array[0, 3].Select(string.Concat);

    [TestMethod]
    public void AChangeSubjectParsesToItsSlugAndTitle() =>
        Gen.Select(Generators.Slug, Generators.Title).Sample((slug, title) =>
            Assert.AreEqual(new ChangeSubject(slug, title), Subject.Parse("fork", $"fork({slug}): {title}")));

    [TestMethod]
    public void AnyNumberOfFixupVerbsNamesTheSameChange() =>
        Gen.Select(Generators.Slug, Generators.Title, Verbs).Where(t => t.Item3.Length > 0).Sample((slug, title, verbs) =>
            Assert.AreEqual(new FixupSubject(slug), Subject.Parse("fork", $"{verbs}fork({slug}): {title}")));

    [TestMethod]
    public void AnyTextParsesToSomethingAndNeverThrows() =>
        Generators.AnyText.Sample(text => Assert.IsNotNull(Subject.Parse("fork", text)));

    [TestMethod]
    public void AnotherPrefixIsNotAChange() =>
        Gen.Select(Generators.Slug, Generators.Title).Sample((slug, title) =>
            Assert.IsInstanceOfType<OtherSubject>(Subject.Parse("fork", $"forks({slug}): {title}")));

    /// <summary>
    /// Commits of a stack: changes with distinct subjects, and fixups that name one of them, some with the number a
    /// squash merge adds, some naming nothing.
    /// </summary>
    private static readonly Gen<List<(string Sha, string Subject)>> Commits =
        Gen.Select(Gen.Int[0, 9], Gen.Int[0, 3], Gen.Int[0, 12], Gen.Bool, (target, verb, kind, numbered) => (target, verb, kind, numbered))
            .List[1, 14]
            .Select(picks =>
            {
                var commits = new List<(string Sha, string Subject)>();
                var changes = new List<string>();
                foreach (var (target, verb, kind, numbered) in picks)
                {
                    var sha = $"{commits.Count:x7}aaaaaaaaa";
                    var suffix = numbered ? $" (#{commits.Count + 1})" : "";
                    if (kind < 6 || changes.Count == 0)
                    {
                        var subject = $"fork(c{changes.Count}_x_y): Change {changes.Count}";
                        changes.Add(subject);
                        commits.Add((sha, subject + suffix));
                    }
                    else if (kind == 12)
                    {
                        commits.Add((sha, "fixup! fork(no_such_change): Nothing" + suffix));
                    }
                    else
                    {
                        var verbText = verb switch { 0 => "fixup! ", 1 => "squash! ", 2 => "amend! ", _ => "fixup! fixup! " };
                        commits.Add((sha, verbText + changes[target % changes.Count] + suffix));
                    }
                }

                return commits;
            });

    [TestMethod]
    public void AFoldPlansEveryCommitOnceAndEachFixupBehindItsChange() =>
        Commits.Sample(commits =>
        {
            var todo = FoldPlan.Todo(commits).Select(line => line.Split(' ')).ToList();

            // Every commit once.
            CollectionAssert.AreEquivalent(commits.Select(commit => commit.Sha).ToList(), todo.Select(step => step[^1]).ToList());

            // Picks keep their order, and the plan starts with one.
            var picks = todo.Where(step => step[0] == "pick").Select(step => step[^1]).ToList();
            CollectionAssert.AreEqual(commits.Select(commit => commit.Sha).Where(picks.Contains).ToList(), picks);
            Assert.AreEqual("pick", todo[0][0]);

            var subjects = commits.ToDictionary(commit => commit.Sha, commit => commit.Subject, StringComparer.Ordinal);
            string? change = null;
            foreach (var step in todo)
            {
                var subject = FoldPlan.WithoutPullRequest(subjects[step[^1]]);
                if (step[0] == "pick")
                {
                    change = subject;
                    if (FoldPlan.IsFixup(subject))
                    {
                        Assert.Contains("no_such_change", subject, "only a fixup that names nothing is picked");
                    }

                    continue;
                }

                // A folded commit sits behind the change it names, and is never a change itself.
                Assert.IsTrue(FoldPlan.IsFixup(subject), subject);
                Assert.EndsWith(change!, subject);
            }
        });

    [TestMethod]
    public void AdoptionRewritesTheSubjectAndLeavesEveryOtherLine() =>
        Gen.Select(Generators.Title, Generators.AnyText, Verbs).Sample((title, body, verbs) =>
        {
            var map = AdoptionMap.Parse("0001\tone_two_three\n").Map!;
            var bodyLines = body.Replace("lake(", "x(", StringComparison.Ordinal);

            var rewritten = SubjectRewrite.Rewrite($"{verbs}lake(0001): {title}\n\n{bodyLines}", "lake", "fork", map);

            Assert.AreEqual($"{verbs}fork(one_two_three): {title}\n\n{bodyLines}", rewritten);
        });
}
