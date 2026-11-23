namespace Oxbow.Core.Adoption;

/// <summary>Rewrites <c>prefix(NNNN)</c> to <c>prefix(slug)</c> in a commit's subject, fixups included.</summary>
public static class SubjectRewrite
{
    private static readonly string[] FixupVerbs = ["fixup! ", "squash! ", "amend! "];

    /// <summary>The change number a subject names, under any number of fixup verbs; null when it names none.</summary>
    public static int? NumberOf(string fromPrefix, string subject)
    {
        ArgumentNullException.ThrowIfNull(subject);
        var rest = StripVerbs(subject);
        var open = fromPrefix + "(";
        if (!rest.StartsWith(open, StringComparison.Ordinal))
        {
            return null;
        }

        var close = rest.IndexOf("):", open.Length, StringComparison.Ordinal);
        return close < 0 ? null : AdoptionMap.Number(rest[open.Length..close]);
    }

    /// <summary>The message with its first line rewritten; the body is left alone. Unchanged when the subject names no change.</summary>
    public static string Rewrite(string message, string fromPrefix, string prefix, AdoptionMap map)
    {
        ArgumentNullException.ThrowIfNull(message);
        ArgumentNullException.ThrowIfNull(map);
        var newline = message.IndexOf('\n', StringComparison.Ordinal);
        var subject = newline < 0 ? message : message[..newline];
        if (NumberOf(fromPrefix, subject) is not { } number || map.Find(number) is not { } entry)
        {
            return message;
        }

        var verbs = subject[..(subject.Length - StripVerbs(subject).Length)];
        var title = StripVerbs(subject)[(StripVerbs(subject).IndexOf("):", StringComparison.Ordinal) + 2)..];
        return $"{verbs}{prefix}({entry.Slug}):{title}" + (newline < 0 ? "" : message[newline..]);
    }

    private static string StripVerbs(string subject)
    {
        while (FixupVerbs.FirstOrDefault(verb => subject.StartsWith(verb, StringComparison.Ordinal)) is { } verb)
        {
            subject = subject[verb.Length..];
        }

        return subject;
    }
}
