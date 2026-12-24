namespace Oxbow.Core.Folding;

/// <summary>
/// Which commit each <c>fixup!</c>, <c>squash!</c> and <c>amend!</c> commit folds into, as the todo of an
/// interactive rebase. Pure: it reads only hashes and subjects.
/// </summary>
/// <remarks>
/// It follows git's autosquash, with one difference. A pull request that is squash-merged gets <c> (#123)</c> at
/// the end of its subject, on the change or on the fixup, and git then finds no commit of that name. The number
/// is left out when subjects are compared.
/// </remarks>
public static class FoldPlan
{
    private static readonly (string Verb, string Step)[] Verbs =
    [
        ("fixup! ", "fixup"),
        ("squash! ", "squash"),
        ("amend! ", "fixup -C"),
    ];

    /// <summary>Whether a subject asks to be folded into another commit.</summary>
    public static bool IsFixup(string subject)
    {
        ArgumentNullException.ThrowIfNull(subject);
        return Verbs.Any(verb => subject.StartsWith(verb.Verb, StringComparison.Ordinal));
    }

    /// <summary>
    /// The rebase's steps for these commits, oldest first: each commit is picked where it was, followed by the
    /// commits that fold into it, in their order. A fixup that names no earlier commit is picked where it was.
    /// </summary>
    public static IReadOnlyList<string> Todo(IReadOnlyList<(string Sha, string Subject)> commits)
    {
        ArgumentNullException.ThrowIfNull(commits);
        var steps = commits.Select(_ => new List<string>()).ToList();
        var home = new int[commits.Count];
        for (var i = 0; i < commits.Count; i++)
        {
            var (sha, subject) = commits[i];
            var (step, named) = Named(subject);
            var target = step is null ? -1 : Find(commits, i, named);
            if (target < 0)
            {
                home[i] = i;
                steps[i].Add($"pick {sha}");
                continue;
            }

            // A fixup of a fixup goes wherever that fixup went.
            home[i] = home[target];
            steps[home[i]].Add($"{step} {sha}");
        }

        return [.. steps.SelectMany(each => each)];
    }

    // The earliest earlier commit the text names: by its whole subject, then by its hash, then by the start of
    // its subject, as git does.
    private static int Find(IReadOnlyList<(string Sha, string Subject)> commits, int before, string named)
    {
        for (var i = 0; i < before; i++)
        {
            if (string.Equals(WithoutPullRequest(commits[i].Subject), named, StringComparison.Ordinal))
            {
                return i;
            }
        }

        // Four digits is the shortest hash git takes. One that fits several commits names none of them.
        if (named.Length >= 4 && named.All(char.IsAsciiHexDigitLower))
        {
            var matches = Enumerable.Range(0, commits.Count).Where(i => commits[i].Sha.StartsWith(named, StringComparison.Ordinal)).Take(2).ToList();
            if (matches is [var only] && only < before)
            {
                return only;
            }
        }

        for (var i = 0; i < before; i++)
        {
            if (commits[i].Subject.StartsWith(named, StringComparison.Ordinal))
            {
                return i;
            }
        }

        return -1;
    }

    // The step a subject asks for and the commit it names: its first verb decides the step, as in git, and every
    // verb is taken off, so a fixup of a fixup names the same commit.
    private static (string? Step, string Named) Named(string subject)
    {
        string? step = null;
        var rest = subject;
        while (Verbs.FirstOrDefault(verb => rest.StartsWith(verb.Verb, StringComparison.Ordinal)) is { Verb: not null } verb)
        {
            step ??= verb.Step;
            rest = rest[verb.Verb.Length..];
        }

        return (step, WithoutPullRequest(rest));
    }

    /// <summary>A subject without the <c> (#123)</c> a squash merge adds to its end.</summary>
    public static string WithoutPullRequest(string subject)
    {
        ArgumentNullException.ThrowIfNull(subject);
        if (!subject.EndsWith(')'))
        {
            return subject;
        }

        var open = subject.LastIndexOf(" (#", StringComparison.Ordinal);
        if (open < 0)
        {
            return subject;
        }

        var number = subject[(open + 3)..^1];
        return number.Length > 0 && number.All(char.IsAsciiDigit) ? subject[..open] : subject;
    }
}
