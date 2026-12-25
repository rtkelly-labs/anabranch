using CsCheck;
using Oxbow.Core.Records;

namespace Oxbow.Core.Tests.Properties;

/// <summary>What the properties are checked on. Small alphabets, so that names collide and edits overlap.</summary>
internal static class Generators
{
    private static readonly Gen<string> Word = Gen.String[Gen.Char['a', 'c'], 1, 2];

    /// <summary>A valid slug: three words joined by <c>_</c>.</summary>
    public static readonly Gen<string> Slug = Gen.Select(Word, Word, Word, (a, b, c) => $"{a}_{b}_{c}");

    /// <summary>A title: starts with a letter, and may hold what subjects do hold, colons and brackets included.</summary>
    public static readonly Gen<string> Title =
        Gen.Select(Gen.Char['A', 'Z'], Gen.String[Gen.Char[" abc:()#!"], 0, 12], (first, rest) => (first + rest).TrimEnd());

    /// <summary>Any text at all, line endings and control characters included.</summary>
    public static readonly Gen<string> AnyText = Gen.String[Gen.Char["ab: -#\"'[],\\|>\r\n\té中_0"], 0, 60];

    /// <summary>
    /// Records for up to ten changes with distinct slugs. Each depends on a few of the others, in either direction,
    /// so cycles happen, and sometimes on a change that is not there.
    /// </summary>
    public static readonly Gen<List<ChangeRecord>> Records =
        Gen.Int[1, 10].SelectMany(count =>
            Gen.Select(
                Gen.Int[0, 2].Array[count],
                Gen.Int[0, count].Array[0, 3].Array[count],
                (groups, needs) => Enumerable.Range(0, count)
                    .Select(i => Record(i, groups[i], [.. needs[i].Where(n => n != i).Distinct()], count))
                    .ToList()));

    /// <summary>The same, but a change depends only on changes before it, so there is no cycle.</summary>
    public static readonly Gen<List<ChangeRecord>> AcyclicRecords =
        Gen.Int[1, 10].SelectMany(count =>
            Gen.Select(
                Gen.Int[0, 2].Array[count],
                Gen.Int[0, count].Array[0, 3].Array[count],
                (groups, needs) => Enumerable.Range(0, count)
                    .Select(i => Record(i, groups[i], [.. needs[i].Where(n => n < i).Distinct()], count))
                    .ToList()));

    public static string SlugOf(int index) => $"c{index}_x_y";

    private static ChangeRecord Record(int index, int group, int[] needs, int count) =>
        new(
            SlugOf(index),
            $"changes/{SlugOf(index)}.md",
            "Title",
            ChangeKind.Code,
            ChangeStatus.ForkOnly,
            [.. needs.Select(n => n == count ? "not_in_stack" : SlugOf(n))],
            Group: group == 0 ? null : group == 1 ? "alpha" : "beta");
}
