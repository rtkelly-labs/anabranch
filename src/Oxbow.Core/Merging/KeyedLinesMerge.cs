namespace Oxbow.Core.Merging;

/// <summary>
/// A three-way merge of a JSON array written one object per line, such as a generated manifest. Each entry is
/// identified by its fields other than the value fields (a hash, say), so an update is applied to the entry it
/// names wherever that entry now sits, instead of to the lines around it. A side that changed one entry's value
/// and a side that added entries beside it therefore merge cleanly, where a line merge would conflict.
/// </summary>
/// <remarks>
/// Four steps: read the three files (<see cref="KeyedFile"/>), put every key in order (<see cref="Weave"/>), decide
/// each entry on its own (<see cref="Resolve"/>), and write the result. A file that could not be written back byte
/// for byte is declined, and the caller falls back to a text merge. Unchanged entries keep their text; a changed
/// entry has only the changed values replaced.
/// </remarks>
public static class KeyedLinesMerge
{
    public static KeyedMergeResult Merge(string ancestor, string ours, string theirs, IReadOnlySet<string> valueFields)
    {
        if (KeyedFile.Parse(ours, valueFields) is not { } mine)
        {
            return KeyedMergeResult.Declined("ours is not one JSON object per line in an array");
        }

        if (KeyedFile.Parse(ancestor, valueFields) is not { } @base || KeyedFile.Parse(theirs, valueFields) is not { } other)
        {
            return KeyedMergeResult.Declined("the ancestor or theirs is not one JSON object per line in an array");
        }

        var twice = new[] { @base, mine, other }.SelectMany(file => file.RepeatedKeys).Distinct().ToList();
        if (twice.Count > 0)
        {
            return KeyedMergeResult.Conflicting([.. twice.Select(key => $"{key}: named more than once")]);
        }

        var (inBase, inOurs, inTheirs) = (@base.ByKey(), mine.ByKey(), other.ByKey());
        var decisions = Weave(mine.Keys, other.Keys)
            .Select(key => Resolve(key, inBase.GetValueOrDefault(key), inOurs.GetValueOrDefault(key), inTheirs.GetValueOrDefault(key)))
            .ToList();

        var conflicts = decisions.SelectMany(decision => decision.Conflicts).ToList();
        return conflicts.Count > 0
            ? KeyedMergeResult.Conflicting(conflicts)
            : KeyedMergeResult.Of(mine.Render([.. decisions.Select(decision => decision.Entry).OfType<KeyedEntry>()]));
    }

    /// <summary>
    /// Every key of either side: ours in their order, and each key only theirs has after the nearest key before it
    /// in theirs that ours has. Those with none before them go before the first key both have; failing that, last.
    /// </summary>
    private static IEnumerable<string> Weave(IReadOnlyList<string> ours, IReadOnlyList<string> theirs)
    {
        var known = ours.ToHashSet(StringComparer.Ordinal);
        var firstShared = theirs.FirstOrDefault(known.Contains);
        var onlyTheirsAfter = theirs.Index()
            .Where(their => !known.Contains(their.Item))
            .ToLookup(their => theirs.Take(their.Index).LastOrDefault(known.Contains), their => their.Item);
        var leading = onlyTheirsAfter[null];

        return firstShared is null
            ? [.. ours, .. leading]
            : ours.SelectMany(key => (string[])[.. key == firstShared ? leading : [], key, .. onlyTheirsAfter[key]]);
    }

    /// <summary>One entry, decided from its three versions; null is a version without it.</summary>
    private static Decision Resolve(string key, KeyedEntry? ancestor, KeyedEntry? ours, KeyedEntry? theirs) =>
        ThreeWay(ancestor?.Text, ours?.Text, theirs?.Text) switch
        {
            Pick.Ours => new(ours),
            Pick.Theirs => new(theirs),
            _ => (ancestor, ours, theirs) switch
            {
                ({ } a, { } o, { } t) => MergeValues(a, o, t),
                (null, _, _) => Conflict($"{key}: added differently on each side"),
                (_, null, _) => Conflict($"{key}: removed in ours, changed in theirs"),
                _ => Conflict($"{key}: changed in ours, removed in theirs"),
            },
        };

    /// <summary>An entry both sides changed: each value from the side that changed it, in ours' text.</summary>
    private static Decision MergeValues(KeyedEntry ancestor, KeyedEntry ours, KeyedEntry theirs)
    {
        if (!ours.HasSameValueNames(ancestor) || !theirs.HasSameValueNames(ancestor))
        {
            return Conflict($"{ours.Key}: a value was added or removed on one side and changed on the other");
        }

        var picks = ours.Values.Keys.ToLookup(name => ThreeWay(ancestor.Values[name].Raw, ours.Values[name].Raw, theirs.Values[name].Raw));
        return picks.Contains(Pick.Neither)
            ? Conflict([.. picks[Pick.Neither].Select(name => $"{ours.Key}: \"{name}\" changed differently on each side")])
            : new(ours.WithValuesOf(theirs, picks[Pick.Theirs]));
    }

    /// <summary>The three-way rule, for an entry and for a value in it: the side that changed wins; both, only if they agree.</summary>
    private static Pick ThreeWay(string? ancestor, string? ours, string? theirs) =>
        ours == theirs || theirs == ancestor ? Pick.Ours
        : ours == ancestor ? Pick.Theirs
        : Pick.Neither;

    private static Decision Conflict(params string[] conflicts) => new(null, conflicts);

    private enum Pick
    {
        Ours,
        Theirs,
        Neither,
    }

    /// <summary>What becomes of one key: the entry to write, null to leave it out, or why it conflicts.</summary>
    private sealed record Decision(KeyedEntry? Entry, IReadOnlyList<string> Conflicts)
    {
        public Decision(KeyedEntry? entry)
            : this(entry, [])
        {
        }
    }
}
