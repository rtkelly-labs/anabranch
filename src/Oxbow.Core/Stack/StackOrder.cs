using Oxbow.Core.Records;

namespace Oxbow.Core.Stack;

/// <summary>The derived order, or the cycles that prevent one.</summary>
/// <param name="Slugs">Every change whose order could be decided, first to last.</param>
/// <param name="Cycles">Each cycle as a path that ends where it starts, such as <c>a, b, a</c>.</param>
public sealed record StackOrderResult(IReadOnlyList<string> Slugs, IReadOnlyList<IReadOnlyList<string>> Cycles)
{
    /// <summary>A change's number: its 1-based position. For display only.</summary>
    public int NumberOf(string slug)
    {
        var index = Slugs.ToList().IndexOf(slug);
        return index < 0 ? 0 : index + 1;
    }
}

/// <summary>
/// The stack's order is derived, never curated (decision 2): every change comes after what it depends on, and
/// changes that are free to go in either order go by group, then slug.
/// </summary>
public static class StackOrder
{
    /// <summary>
    /// Kahn's algorithm over <c>depends_on</c>, taking the lowest <c>(group ?? "", slug)</c> among the changes that
    /// are ready. A dependency outside the records is ignored here; the rules report it.
    /// </summary>
    public static StackOrderResult Derive(IEnumerable<ChangeRecord> records)
    {
        var bySlug = records.ToDictionary(record => record.Slug, StringComparer.Ordinal);
        var needs = bySlug.Values.ToDictionary(
            record => record.Slug,
            record => record.DependsOn.Where(bySlug.ContainsKey).ToHashSet(StringComparer.Ordinal),
            StringComparer.Ordinal);
        var neededBy = bySlug.Keys.ToDictionary(slug => slug, _ => new List<string>(), StringComparer.Ordinal);
        foreach (var (slug, dependencies) in needs)
        {
            foreach (var dependency in dependencies)
            {
                neededBy[dependency].Add(slug);
            }
        }

        var waiting = needs.ToDictionary(entry => entry.Key, entry => entry.Value.Count, StringComparer.Ordinal);
        var ready = new SortedSet<(string Group, string Slug)>(
            waiting.Where(entry => entry.Value == 0).Select(entry => Key(bySlug[entry.Key])),
            Comparer<(string Group, string Slug)>.Create(Compare));
        var order = new List<string>();
        while (ready.Min is { Slug: not null } next)
        {
            ready.Remove(next);
            order.Add(next.Slug);
            foreach (var dependent in neededBy[next.Slug])
            {
                if (--waiting[dependent] == 0)
                {
                    ready.Add(Key(bySlug[dependent]));
                }
            }
        }

        var left = needs.Keys.Where(slug => !order.Contains(slug, StringComparer.Ordinal)).ToHashSet(StringComparer.Ordinal);
        return new StackOrderResult(order, Cycles(left, needs));
    }

    private static (string Group, string Slug) Key(ChangeRecord record) => (record.Group ?? "", record.Slug);

    private static int Compare((string Group, string Slug) a, (string Group, string Slug) b)
    {
        var byGroup = string.CompareOrdinal(a.Group, b.Group);
        return byGroup != 0 ? byGroup : string.CompareOrdinal(a.Slug, b.Slug);
    }

    /// <summary>
    /// The cycles among the changes Kahn's algorithm could not place, found depth first from the lowest slug. Each
    /// is named from its lowest slug, following <c>depends_on</c>, and named once.
    /// </summary>
    private static List<IReadOnlyList<string>> Cycles(HashSet<string> left, Dictionary<string, HashSet<string>> needs)
    {
        var cycles = new List<IReadOnlyList<string>>();
        var named = new HashSet<string>(StringComparer.Ordinal);
        var done = new HashSet<string>(StringComparer.Ordinal);
        var path = new List<string>();

        void Visit(string slug)
        {
            var at = path.IndexOf(slug);
            if (at >= 0)
            {
                var cycle = Rotate(path[at..]);
                if (named.Add(string.Join(' ', cycle)))
                {
                    cycles.Add([.. cycle, cycle[0]]);
                }

                return;
            }

            if (!done.Add(slug))
            {
                return;
            }

            path.Add(slug);
            foreach (var dependency in needs[slug].Where(left.Contains).Order(StringComparer.Ordinal))
            {
                Visit(dependency);
            }

            path.RemoveAt(path.Count - 1);
        }

        foreach (var slug in left.Order(StringComparer.Ordinal))
        {
            Visit(slug);
        }

        return cycles;
    }

    // The same cycle, starting from its lowest slug.
    private static List<string> Rotate(List<string> cycle)
    {
        var lowest = cycle.IndexOf(cycle.Min(StringComparer.Ordinal)!);
        return [.. cycle[lowest..], .. cycle[..lowest]];
    }
}
