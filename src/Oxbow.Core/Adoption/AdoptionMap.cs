using System.Globalization;
using Oxbow.Core.Records;

namespace Oxbow.Core.Adoption;

/// <summary>One line of the map: a numbered change and the slug, and group, it becomes.</summary>
public sealed record AdoptionEntry(int Number, string Slug, string? Group);

/// <summary>
/// The map file <c>oxbow adopt-records</c> reads: one line per change, <c>NNNN&lt;TAB&gt;slug&lt;TAB&gt;group</c>,
/// where the group may be empty. Choosing slugs and groups is a person's or an agent's judgement; Oxbow never
/// invents them.
/// </summary>
public sealed class AdoptionMap
{
    private readonly Dictionary<int, AdoptionEntry> _entries;

    private AdoptionMap(Dictionary<int, AdoptionEntry> entries) => _entries = entries;

    public IReadOnlyCollection<AdoptionEntry> Entries => _entries.Values;

    /// <summary>The entry for a number; null when the map has none.</summary>
    public AdoptionEntry? Find(int number) => _entries.GetValueOrDefault(number);

    /// <summary>Reads a map. Blank lines and lines starting with <c>#</c> are skipped. Never throws for what the text says.</summary>
    public static (AdoptionMap? Map, IReadOnlyList<string> Problems) Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var entries = new Dictionary<int, AdoptionEntry>();
        var slugs = new Dictionary<string, int>(StringComparer.Ordinal);
        var problems = new List<string>();
        var lines = text.ReplaceLineEndings("\n").Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            var line = lines[i];
            if (line.Trim().Length == 0 || line.StartsWith('#'))
            {
                continue;
            }

            var parts = line.Split('\t');
            if (parts.Length is < 2 or > 3 || Number(parts[0]) is not { } number)
            {
                problems.Add($"line {i + 1} is not NNNN<TAB>slug<TAB>group");
                continue;
            }

            var slug = parts[1].Trim();
            var group = parts.Length == 3 && parts[2].Trim().Length > 0 ? parts[2].Trim() : null;
            if (!Slug.IsValid(slug))
            {
                problems.Add($"line {i + 1}: '{slug}' is not three lower-case words joined by underscores");
            }
            else if (group is not null && FlatFrontmatterReader.Write(group) is null)
            {
                problems.Add($"line {i + 1}: the group '{group}' cannot be written in a record");
            }
            else if (slugs.TryGetValue(slug, out var other))
            {
                problems.Add($"line {i + 1}: '{slug}' is already the slug of {other:D4}");
            }
            else if (!entries.TryAdd(number, new AdoptionEntry(number, slug, group)))
            {
                problems.Add($"line {i + 1}: {number:D4} appears twice");
            }
            else
            {
                slugs[slug] = number;
            }
        }

        return problems.Count > 0 ? (null, problems) : (new AdoptionMap(entries), []);
    }

    /// <summary>What is wrong with the map for a stack whose changes have these numbers: every one mapped, and no other.</summary>
    public IReadOnlyList<string> Check(IReadOnlyCollection<int> stack)
    {
        ArgumentNullException.ThrowIfNull(stack);
        var problems = new List<string>();
        problems.AddRange(stack.Where(number => !_entries.ContainsKey(number)).Order().Select(number => $"{number:D4} is in the stack but not the map"));
        problems.AddRange(_entries.Keys.Where(number => !stack.Contains(number)).Order().Select(number => $"{number:D4} is in the map but not the stack"));
        return problems;
    }

    /// <summary>A change number, as written in a subject, a record's name or a map: digits only.</summary>
    public static int? Number(string text) =>
        text.Length > 0 && text.All(char.IsAsciiDigit) && int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var number)
            ? number
            : null;
}
