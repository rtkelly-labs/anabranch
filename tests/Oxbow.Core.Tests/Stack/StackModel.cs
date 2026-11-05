using Oxbow.Core.Stack;

namespace Oxbow.Core.Tests.Stack;

/// <summary>
/// A deliberately naive model of <see cref="Fork"/> for model-based tests: mutable, quadratic, and written
/// from the design documents rather than from the stack's code. The order is found by repeatedly taking the least
/// change whose dependencies are all placed; a cycle is found from the reachability of every pair. Where several
/// refusals apply, the model checks in the same order as the stack, since the documents do not say which wins.
/// </summary>
sealed class StackModel
{
    sealed record Entry(string Slug, int Wave, string Group, List<string> DependsOn, IReadOnlyList<Edit> Edits);

    Dictionary<string, Entry> changes = new(StringComparer.Ordinal);

    public StackModel(Tree upstream) => Upstream = upstream;

    public Tree Upstream { get; private set; }

    public IReadOnlyCollection<string> Slugs => changes.Keys;

    public IReadOnlyList<string> DependenciesOf(string slug) => changes[slug].DependsOn;

    public IReadOnlyList<Edit> EditsOf(string slug) => changes[slug].Edits;

    public int WaveOf(string slug) => changes[slug].Wave;

    public Refusal? Add(Change change)
    {
        if (changes.ContainsKey(change.Slug))
        {
            return Refuse(RefusalKind.DuplicateSlug, change.Slug);
        }
        var paths = change.Edits.Select(e => e.Path).ToList();
        if (paths.Count == 0 || paths.Distinct().Count() != paths.Count)
        {
            return Refuse(RefusalKind.InvalidEdits, change.Slug);
        }
        var dependsOn = new List<string>();
        foreach (var dependency in change.DependsOn)
        {
            if (!dependsOn.Contains(dependency))
            {
                dependsOn.Add(dependency);
            }
        }
        foreach (var dependency in dependsOn)
        {
            if (dependency == change.Slug)
            {
                return Refuse(RefusalKind.SelfDependency, change.Slug);
            }
            if (!changes.TryGetValue(dependency, out var target))
            {
                return Refuse(RefusalKind.UnknownChange, dependency);
            }
            if (target.Wave > change.Wave)
            {
                return Refuse(RefusalKind.OuterWaveDependency, change.Slug, dependency);
            }
        }
        changes[change.Slug] = new Entry(change.Slug, change.Wave, change.Group, dependsOn, [.. change.Edits]);
        return null;
    }

    public Refusal? AddDependency(string slug, string dependency)
    {
        if (!changes.TryGetValue(slug, out var change))
        {
            return Refuse(RefusalKind.UnknownChange, slug);
        }
        if (!changes.TryGetValue(dependency, out var target))
        {
            return Refuse(RefusalKind.UnknownChange, dependency);
        }
        if (slug == dependency)
        {
            return Refuse(RefusalKind.SelfDependency, slug);
        }
        if (change.DependsOn.Contains(dependency))
        {
            return Refuse(RefusalKind.DependencyUnchanged, slug, dependency);
        }
        if (target.Wave > change.Wave)
        {
            return Refuse(RefusalKind.OuterWaveDependency, slug, dependency);
        }
        if (Reaches(dependency, slug))
        {
            var cycle = changes.Keys.Where(c => Reaches(dependency, c) && Reaches(c, slug)).Order(StringComparer.Ordinal);
            return Refuse(RefusalKind.Cycle, [.. cycle]);
        }
        change.DependsOn.Add(dependency);
        return null;
    }

    public Refusal? RemoveDependency(string slug, string dependency)
    {
        if (!changes.TryGetValue(slug, out var change))
        {
            return Refuse(RefusalKind.UnknownChange, slug);
        }
        if (!change.DependsOn.Remove(dependency))
        {
            return Refuse(RefusalKind.DependencyUnchanged, slug, dependency);
        }
        return null;
    }

    public Refusal? Retire(string slug)
    {
        if (!changes.ContainsKey(slug))
        {
            return Refuse(RefusalKind.UnknownChange, slug);
        }
        var dependents = changes.Values.Where(c => c.DependsOn.Contains(slug)).Select(c => c.Slug).Order(StringComparer.Ordinal).ToArray();
        if (dependents.Length > 0)
        {
            return Refuse(RefusalKind.HasDependents, dependents);
        }
        changes.Remove(slug);
        return null;
    }

    public List<string> Order()
    {
        var placed = new List<string>();
        while (true)
        {
            var next = changes.Values
                .Where(c => !placed.Contains(c.Slug) && c.DependsOn.All(placed.Contains))
                .OrderBy(c => c.Wave)
                .ThenBy(c => c.Group, StringComparer.Ordinal)
                .ThenBy(c => c.Slug, StringComparer.Ordinal)
                .FirstOrDefault();
            if (next is null)
            {
                return placed;
            }
            placed.Add(next.Slug);
        }
    }

    public ApplyResult Apply()
    {
        var tree = Upstream;
        foreach (var slug in Order())
        {
            foreach (var edit in changes[slug].Edits)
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

    /// <summary>
    /// Retires the changes upstream took in (the first to edit each of their files, and each edit goes from the old
    /// upstream to the new one), replays the rest, and restores everything if one does not apply.
    /// </summary>
    public (List<string> Retired, string? StoppedSlug, string? StoppedPath) Rebaseline(Tree upstream)
    {
        var retired = new List<string>();
        var touched = new List<string>();
        foreach (var slug in Order())
        {
            var edits = changes[slug].Edits;
            if (edits.All(e => !touched.Contains(e.Path) && Upstream[e.Path] == e.Before && upstream[e.Path] == e.After))
            {
                retired.Add(slug);
            }
            touched.AddRange(edits.Select(e => e.Path));
        }
        var saved = (Upstream, changes);
        changes = changes.Values
            .Where(c => !retired.Contains(c.Slug))
            .ToDictionary(c => c.Slug, c => c with { DependsOn = c.DependsOn.Where(d => !retired.Contains(d)).ToList() }, StringComparer.Ordinal);
        Upstream = upstream;
        var replay = Apply();
        if (replay.Tree is null)
        {
            (Upstream, changes) = saved;
        }
        return (retired, replay.ConflictSlug, replay.ConflictPath);
    }

    /// <summary>Whether <paramref name="to"/> is <paramref name="from"/> or one of its dependencies, transitively.</summary>
    bool Reaches(string from, string to)
    {
        var frontier = new List<string> { from };
        for (var i = 0; i < frontier.Count; i++)
        {
            if (frontier[i] == to)
            {
                return true;
            }
            frontier.AddRange(changes[frontier[i]].DependsOn.Where(d => !frontier.Contains(d)));
        }
        return false;
    }

    static Refusal Refuse(RefusalKind kind, params string[] names) => new(kind, [.. names]);
}
