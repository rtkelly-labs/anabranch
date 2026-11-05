using CsCheck;
using Oxbow.Core.Stack;

namespace Oxbow.Core.Tests.Stack;

/// <summary>
/// One operation in a generated sequence. Operations hold small numbers, not slugs, and are resolved against the model
/// when they run, so a sequence stays meaningful as the stack changes and shrinks well.
/// </summary>
abstract record Operation;

/// <summary>Adds a change whose edits start from the top of the stack, as a change recorded on the fork would.</summary>
sealed record AddOperation(int Slug, int Wave, int Group, int[] DependsOn, (int Path, int Content)[] Edits) : Operation
{
    public Change Resolve(StackModel model)
    {
        var slugs = model.Order();
        var top = model.Apply().Tree ?? model.Upstream;
        return new Change(
            StackGen.Slugs[Slug],
            Wave,
            StackGen.Groups[Group],
            [.. DependsOn.Select(d => slugs.Count == 0 ? StackGen.Slugs[d % StackGen.Slugs.Length] : slugs[d % slugs.Count])],
            [.. Edits.Select(e => new Edit(StackGen.Paths[e.Path], top[StackGen.Paths[e.Path]], StackGen.Contents[e.Content]))]);
    }

    public override string ToString() =>
        $"Add({StackGen.Slugs[Slug]}, wave {Wave}, {StackGen.Groups[Group]}, deps [{string.Join(", ", DependsOn)}], " +
        $"edits [{string.Join(", ", Edits.Select(e => $"{StackGen.Paths[e.Path]}={StackGen.Contents[e.Content] ?? "-"}"))}])";
}

/// <summary>Makes one existing change depend on another, which reorders the stack or is refused.</summary>
sealed record AddDependencyOperation(int Slug, int Dependency) : Operation
{
    public (string Slug, string Dependency) Resolve(StackModel model) =>
        (StackGen.Existing(model, Slug), StackGen.Existing(model, Dependency));
}

/// <summary>Removes one of the dependencies the stack has, when it has any.</summary>
sealed record RemoveDependencyOperation(int Slug, int Dependency) : Operation
{
    public (string Slug, string Dependency) Resolve(StackModel model)
    {
        var withDependencies = model.Order().Where(s => model.DependenciesOf(s).Count > 0).ToList();
        if (withDependencies.Count == 0)
        {
            return (StackGen.Existing(model, Slug), StackGen.Existing(model, Dependency));
        }
        var slug = withDependencies[Slug % withDependencies.Count];
        var dependencies = model.DependenciesOf(slug);
        return (slug, dependencies[Dependency % dependencies.Count]);
    }
}

sealed record RetireOperation(int Slug) : Operation
{
    public string Resolve(StackModel model) => StackGen.Existing(model, Slug);
}

/// <summary>Moves to a new upstream: the old one with some files changed, and sometimes with one change taken in.</summary>
sealed record RebaselineOperation((int Path, int Content)[] Edits, int Absorb) : Operation
{
    public Tree Resolve(StackModel model)
    {
        var upstream = model.Upstream;
        foreach (var (path, content) in Edits)
        {
            upstream = upstream.With(StackGen.Paths[path], StackGen.Contents[content]);
        }
        var slugs = model.Order();
        var absorb = Absorb % (slugs.Count + 1);
        if (absorb < slugs.Count)
        {
            foreach (var edit in model.EditsOf(slugs[absorb]))
            {
                upstream = upstream.With(edit.Path, edit.After);
            }
        }
        return upstream;
    }

    public override string ToString() =>
        $"Rebaseline(edits [{string.Join(", ", Edits.Select(e => $"{StackGen.Paths[e.Path]}={StackGen.Contents[e.Content] ?? "-"}"))}], absorb {Absorb})";
}

/// <summary>An upstream tree, the operations switched on for this sequence, and the sequence.</summary>
sealed record Scenario(Tree Upstream, bool[] Enabled, List<Operation> Operations);

static class StackGen
{
    public static readonly string[] Slugs =
    [
        "bss_int16_columns", "data_page_v2", "dict_page_fix", "page_index_write", "half_time_types",
        "decimal_scale_fix", "writer_double_dispose", "aot_trim_safe", "stats_nan_order", "utf8_name_check",
    ];

    public static readonly string[] Groups = ["encodings", "schema", "statistics"];

    public static readonly string[] Paths = ["a.cs", "b.cs", "c.cs", "d.cs"];

    /// <summary>Few contents, so edits often agree with upstream or with each other; null is an absent file.</summary>
    public static readonly string?[] Contents = ["v0", "v1", "v2", "v3", null];

    public static string Existing(StackModel model, int index)
    {
        var slugs = model.Order();
        return slugs.Count == 0 ? Slugs[index % Slugs.Length] : slugs[index % slugs.Count];
    }

    static readonly Gen<(int, int)> FileEdit = Gen.Select(Gen.Int[0, Paths.Length - 1], Gen.Int[0, Contents.Length - 1]);

    public static readonly Gen<Tree> Upstream = FileEdit.Array[0, Paths.Length].Select(edits =>
    {
        var tree = Tree.Empty;
        foreach (var (path, content) in edits)
        {
            tree = tree.With(Paths[path], Contents[content]);
        }
        return tree;
    });

    public static readonly Gen<Operation> Add = Gen.Select(
        Gen.Int[0, Slugs.Length - 1], Gen.Int[1, 3], Gen.Int[0, Groups.Length - 1], Gen.Int[0, 99].Array[0, 2], FileEdit.Array[0, 2],
        (slug, wave, group, dependsOn, edits) => (Operation)new AddOperation(slug, wave, group, dependsOn, edits));

    /// <summary>The operations a swarm configuration can switch off; adding is always on.</summary>
    static readonly Gen<Operation>[] Optional =
    [
        Gen.Select(Gen.Int[0, 99], Gen.Int[0, 99], (slug, dependency) => (Operation)new AddDependencyOperation(slug, dependency)),
        Gen.Select(Gen.Int[0, 99], Gen.Int[0, 99], (slug, dependency) => (Operation)new RemoveDependencyOperation(slug, dependency)),
        Gen.Int[0, 99].Select(slug => (Operation)new RetireOperation(slug)),
        Gen.Select(FileEdit.Array[0, 2], Gen.Int[0, 99], (edits, absorb) => (Operation)new RebaselineOperation(edits, absorb)),
    ];

    public static Gen<Scenario> Scenarios(bool swarm) =>
        Upstream.SelectMany(
            swarm ? Gen.Bool.Array[Optional.Length] : Gen.Const(Enumerable.Repeat(true, Optional.Length).ToArray()),
            (upstream, enabled) =>
            {
                IGen<Operation>[] operations = [Add, .. Optional.Where((_, i) => enabled[i])];
                return Gen.OneOf(operations).List[1, 40].Select(list => new Scenario(upstream, enabled, list));
            });

    public static string Describe(Scenario scenario) =>
        $"upstream {scenario.Upstream}, enabled [{string.Join(", ", scenario.Enabled)}]\n" +
        string.Join("\n", scenario.Operations.Select((o, i) => $"  {i + 1}. {o}"));
}
