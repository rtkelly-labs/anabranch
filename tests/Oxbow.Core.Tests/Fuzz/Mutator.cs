namespace Oxbow.Core.Tests.Fuzz;

/// <summary>
/// Makes a new input out of the corpus: one of its texts, changed a few times in the ways that break parsers
/// (a character flipped, a span cut, doubled or moved, two texts spliced, a token of the format dropped in).
/// </summary>
public sealed class Mutator(Random random, IReadOnlyList<string> corpus)
{
    // What the formats Oxbow reads are made of, and what text files hide.
    private static readonly string[] Tokens =
    [
        "---\n", "---", "\n", "\r\n", "\r", "\t", " ", ": ", ":", "[", "]", ", ", ",", "\"", "'", "\\", "#", "|", ">", "{", "}",
        "slug: ", "title: ", "status: ", "kind: ", "evidence: ", "depends_on: ", "group: ", "upstream: ", "wave: ",
        "fork-only", "code", "addition", "failing-test", "[]", "a_b_c", "fixup! ", "squash! ", "amend! ", "fork(", "): ", " (#12)",
        "\"sha256\": \"", "\"member\": \"", "<<<<<<<", "=======", ">>>>>>>", "0001", "-1", "99999999999999999999",
        "\0", "\uFEFF", "\u00A0", "\u2028", "é", "日本", "\U0001F600", "\uD800",
    ];

    public string Next()
    {
        var text = corpus[random.Next(corpus.Count)];
        for (var edits = 1 + random.Next(4); edits > 0; edits--)
        {
            text = Mutate(text);
        }

        return text;
    }

    private string Mutate(string text)
    {
        var at = random.Next(text.Length + 1);
        var length = Math.Min(random.Next(1, 24), text.Length - at);
        switch (random.Next(9))
        {
            case 0: return text.Insert(at, Tokens[random.Next(Tokens.Length)]);
            case 1: return text.Remove(at, length);
            case 2: return text.Insert(at, text.Substring(at, length));
            case 3: return length == 0 ? text : text.Remove(at, 1).Insert(at, ((char)random.Next(1, 0x250)).ToString());
            case 4:
                var other = corpus[random.Next(corpus.Count)];
                return text[..at] + other[random.Next(other.Length + 1)..];
            case 5:
                var moved = text.Substring(at, length);
                var rest = text.Remove(at, length);
                return rest.Insert(random.Next(rest.Length + 1), moved);
            case 6: return text.Replace("\n", random.Next(2) == 0 ? "\r\n" : "\r", StringComparison.Ordinal);
            case 7: return text[..at];
            default: return string.Concat(Enumerable.Repeat(text, random.Next(2, 4)));
        }
    }
}
