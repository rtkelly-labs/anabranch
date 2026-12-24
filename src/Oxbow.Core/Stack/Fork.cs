using System.Collections.Immutable;

namespace Oxbow.Core.Stack;

/// <summary>
/// Upstream's tree and the changes recorded on it, held in memory and never mutated. Every operation returns a new
/// stack or a refusal. The rules are those of docs/design/changes.md and docs/design/waves.md.
/// </summary>
public sealed class Fork
{
    Fork(Tree upstream, ImmutableSortedDictionary<string, Change> changes)
    {
        Upstream = upstream;
        Changes = changes;
    }

    public Tree Upstream { get; }

    public ImmutableSortedDictionary<string, Change> Changes { get; }

    public static Fork On(Tree upstream) =>
        new(upstream, ImmutableSortedDictionary.Create<string, Change>(StringComparer.Ordinal));

    /// <summary>
    /// Adds a change. Its dependencies must already be in the stack and in its own wave or an inner one, so adding
    /// never closes a cycle. A dependency named twice is kept once.
    /// </summary>
    public StackResult Add(Change change)
    {
        ArgumentNullException.ThrowIfNull(change);
        if (Changes.ContainsKey(change.Slug))
        {
            return StackResult.Refused(RefusalKind.DuplicateSlug, change.Slug);
        }
        if (change.Edits.IsDefaultOrEmpty || change.Edits.Select(e => e.Path).Distinct(StringComparer.Ordinal).Count() != change.Edits.Length)
        {
            return StackResult.Refused(RefusalKind.InvalidEdits, change.Slug);
        }
        var dependsOn = change.DependsOn.IsDefault ? [] : change.DependsOn.Distinct(StringComparer.Ordinal).ToImmutableArray();
        foreach (var dependency in dependsOn)
        {
            if (dependency == change.Slug)
            {
                return StackResult.Refused(RefusalKind.SelfDependency, change.Slug);
            }
            if (!Changes.TryGetValue(dependency, out var target))
            {
                return StackResult.Refused(RefusalKind.UnknownChange, dependency);
            }
            if (target.Wave > change.Wave)
            {
                return StackResult.Refused(RefusalKind.OuterWaveDependency, change.Slug, dependency);
            }
        }
        return StackResult.Accepted(new(Upstream, Changes.Add(change.Slug, change with { DependsOn = dependsOn })));
    }

    /// <summary>Makes one change depend on another: this is how the order is changed, since it is never curated.</summary>
    public StackResult AddDependency(string slug, string dependency)
    {
        if (!Changes.TryGetValue(slug, out var change))
        {
            return StackResult.Refused(RefusalKind.UnknownChange, slug);
        }
        if (!Changes.TryGetValue(dependency, out var target))
        {
            return StackResult.Refused(RefusalKind.UnknownChange, dependency);
        }
        if (slug == dependency)
        {
            return StackResult.Refused(RefusalKind.SelfDependency, slug);
        }
        if (change.DependsOn.Contains(dependency))
        {
            return StackResult.Refused(RefusalKind.DependencyUnchanged, slug, dependency);
        }
        if (target.Wave > change.Wave)
        {
            return StackResult.Refused(RefusalKind.OuterWaveDependency, slug, dependency);
        }

        // The new edge slug -> dependency closes a cycle through every change that the dependency reaches and that
        // reaches the slug.
        var fromDependency = Reachable(dependency, c => Changes[c].DependsOn);
        if (fromDependency.Contains(slug))
        {
            var dependents = Dependents();
            var toSlug = Reachable(slug, c => dependents[c]);
            return StackResult.Refused(RefusalKind.Cycle, [.. fromDependency.Intersect(toSlug).Order(StringComparer.Ordinal)]);
        }
        return StackResult.Accepted(new(Upstream, Changes.SetItem(slug, change with { DependsOn = change.DependsOn.Add(dependency) })));
    }

    public StackResult RemoveDependency(string slug, string dependency)
    {
        if (!Changes.TryGetValue(slug, out var change))
        {
            return StackResult.Refused(RefusalKind.UnknownChange, slug);
        }
        if (!change.DependsOn.Contains(dependency))
        {
            return StackResult.Refused(RefusalKind.DependencyUnchanged, slug, dependency);
        }
        return StackResult.Accepted(new(Upstream, Changes.SetItem(slug, change with { DependsOn = change.DependsOn.Remove(dependency) })));
    }

    /// <summary>Drops a change from the stack. A change that others depend on cannot be retired; they are named.</summary>
    public StackResult Retire(string slug)
    {
        if (!Changes.ContainsKey(slug))
        {
            return StackResult.Refused(RefusalKind.UnknownChange, slug);
        }
        var dependents = Dependents()[slug];
        if (dependents.Count > 0)
        {
            return StackResult.Refused(RefusalKind.HasDependents, [.. dependents.Order(StringComparer.Ordinal)]);
        }
        return StackResult.Accepted(new(Upstream, Changes.Remove(slug)));
    }

    /// <summary>
    /// The derived order: inner waves first; inside a wave every change after its dependencies, and changes free
    /// to go next taken by group, then slug.
    /// </summary>
    public ImmutableArray<string> Order()
    {
        var waiting = Changes.Values.ToDictionary(c => c.Slug, c => c.DependsOn.Length, StringComparer.Ordinal);
        var dependents = Dependents();
        var ready = new SortedSet<Change>(Changes.Values.Where(c => c.DependsOn.IsEmpty), ReadyOrder.Instance);
        var order = ImmutableArray.CreateBuilder<string>(Changes.Count);
        while (ready.Count > 0)
        {
            var next = ready.Min!;
            ready.Remove(next);
            order.Add(next.Slug);
            foreach (var dependent in dependents[next.Slug])
            {
                if (--waiting[dependent] == 0)
                {
                    ready.Add(Changes[dependent]);
                }
            }
        }
        return order.ToImmutable();
    }

    /// <summary>Applies every change to upstream in order, stopping at the first that does not apply.</summary>
    public ApplyResult Apply() => ApplyTo(Upstream, Order());

    /// <summary>
    /// Moves the stack onto a new upstream. A change upstream has taken in is retired first, and dropped from the
    /// dependencies of the changes after it: it is the first in the stack to edit each of its files, and each edit goes
    /// from the old upstream to the new one. Matching the new upstream alone is not enough, since a revert, or a later
    /// change on the same file, also ends where upstream already is. The rest are replayed in order; at the first that
    /// does not apply the rebaseline stops and the stack is unchanged.
    /// </summary>
    public RebaselineResult Rebaseline(Tree upstream)
    {
        ArgumentNullException.ThrowIfNull(upstream);
        var touched = new HashSet<string>(StringComparer.Ordinal);
        var taken = ImmutableArray.CreateBuilder<string>();
        foreach (var slug in Order())
        {
            var edits = Changes[slug].Edits;
            if (edits.All(e => !touched.Contains(e.Path) && Upstream[e.Path] == e.Before && upstream[e.Path] == e.After))
            {
                taken.Add(slug);
            }
            touched.UnionWith(edits.Select(e => e.Path));
        }
        var retired = taken.ToImmutable();
        var kept = Changes.RemoveRange(retired);
        foreach (var change in kept.Values)
        {
            kept = kept.SetItem(change.Slug, change with { DependsOn = change.DependsOn.RemoveRange(retired) });
        }
        var rebased = new Fork(upstream, kept);
        var replay = rebased.Apply();
        return replay.Tree is null
            ? new RebaselineResult(retired, null, replay.ConflictSlug, replay.ConflictPath)
            : new RebaselineResult(retired, rebased, null, null);
    }

    ApplyResult ApplyTo(Tree tree, ImmutableArray<string> order)
    {
        foreach (var slug in order)
        {
            foreach (var edit in Changes[slug].Edits)
            {
                if (tree[edit.Path] != edit.Before)
                {
                    return new ApplyResult(null, slug, edit.Path);
                }
                tree = tree.With(edit.Path, edit.After);
            }
        }
        return new ApplyResult(tree, null, null);
    }

    Dictionary<string, List<string>> Dependents()
    {
        var dependents = Changes.Keys.ToDictionary(s => s, _ => new List<string>(), StringComparer.Ordinal);
        foreach (var change in Changes.Values)
        {
            foreach (var dependency in change.DependsOn)
            {
                dependents[dependency].Add(change.Slug);
            }
        }
        return dependents;
    }

    static HashSet<string> Reachable(string start, Func<string, IEnumerable<string>> next)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal) { start };
        var todo = new Queue<string>();
        todo.Enqueue(start);
        while (todo.TryDequeue(out var current))
        {
            foreach (var other in next(current))
            {
                if (seen.Add(other))
                {
                    todo.Enqueue(other);
                }
            }
        }
        return seen;
    }

    sealed class ReadyOrder : IComparer<Change>
    {
        public static readonly ReadyOrder Instance = new();

        public int Compare(Change? x, Change? y)
        {
            if (x is null || y is null)
            {
                return (x is null).CompareTo(y is null);
            }
            var byWave = x.Wave.CompareTo(y.Wave);
            if (byWave != 0)
            {
                return byWave;
            }
            var byGroup = string.CompareOrdinal(x.Group, y.Group);
            return byGroup != 0 ? byGroup : string.CompareOrdinal(x.Slug, y.Slug);
        }
    }
}
