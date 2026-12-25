using Oxbow.Core.Records;

namespace Oxbow.Core.Stack;

/// <summary>What a commit's subject says it is.</summary>
public abstract record Subject
{
    internal Subject()
    {
    }

    private static readonly string[] FixupVerbs = ["fixup! ", "squash! ", "amend! "];

    public static Subject Parse(string prefix, string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var rest = text;
        var fixup = false;
        while (FixupVerbs.FirstOrDefault(verb => rest.StartsWith(verb, StringComparison.Ordinal)) is { } verb)
        {
            rest = rest[verb.Length..];
            fixup = true;
        }

        if (ParseChange(prefix, rest) is not { } change)
        {
            return new OtherSubject();
        }

        return fixup ? new FixupSubject(change.Slug) : change;
    }

    private static ChangeSubject? ParseChange(string prefix, string text)
    {
        var open = prefix + "(";
        if (!text.StartsWith(open, StringComparison.Ordinal))
        {
            return null;
        }

        var close = text.IndexOf("): ", open.Length, StringComparison.Ordinal);
        if (close < 0)
        {
            return null;
        }

        var slug = text[open.Length..close];
        var title = text[(close + 3)..];
        return Records.Slug.IsValid(slug) && title.Length > 0 && !char.IsWhiteSpace(title[0]) ? new ChangeSubject(slug, title) : null;
    }
}

/// <summary>A change: <c>&lt;prefix&gt;(&lt;slug&gt;): &lt;title&gt;</c>.</summary>
public sealed record ChangeSubject(string Slug, string Title) : Subject;

/// <summary>A fixup, squash or amend of a change, waiting to be folded into it.</summary>
public sealed record FixupSubject(string Slug) : Subject;

/// <summary>Anything else.</summary>
public sealed record OtherSubject : Subject;
