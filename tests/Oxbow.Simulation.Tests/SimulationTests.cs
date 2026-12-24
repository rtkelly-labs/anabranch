using System.Globalization;

namespace Oxbow.Simulation.Tests;

/// <summary>
/// Runs <see cref="ForkLife"/> over a range of seeds. <c>OXBOW_SIMULATION_SEED</c> replays one seed;
/// <c>OXBOW_SIMULATION_SEEDS</c> and <c>OXBOW_SIMULATION_STEPS</c> set how many seeds and steps (CI's nightly run
/// asks for many more than a pull request does).
/// </summary>
[TestClass]
public sealed class SimulationTests
{
    private static int Setting(string name, int otherwise) =>
        int.TryParse(Environment.GetEnvironmentVariable(name), CultureInfo.InvariantCulture, out var value) ? value : otherwise;

    private static int Steps => Setting("OXBOW_SIMULATION_STEPS", 30);

    [AssemblyInitialize]
    public static void FixTheWorld(TestContext context)
    {
        // Nothing from the machine: its git configuration, or the time, which a rewrite stamps on the commits it makes.
        var none = Path.Combine(Path.GetTempPath(), "oxbow-simulation-gitconfig");
        File.WriteAllText(none, "");
        Environment.SetEnvironmentVariable("GIT_CONFIG_GLOBAL", none);
        Environment.SetEnvironmentVariable("GIT_CONFIG_NOSYSTEM", "1");
        Environment.SetEnvironmentVariable("GIT_COMMITTER_DATE", SimulationRepository.RewriteTime);
    }

    public static IEnumerable<object[]> Seeds
    {
        get
        {
            if (Setting("OXBOW_SIMULATION_SEED", 0) is var one and not 0)
            {
                return [[one]];
            }

            var first = Setting("OXBOW_SIMULATION_FIRST_SEED", 1);
            return Enumerable.Range(first, Setting("OXBOW_SIMULATION_SEEDS", 12)).Select(seed => new object[] { seed });
        }
    }

    [TestMethod]
    [DynamicData(nameof(Seeds))]
    public void TheInvariantsHoldWhateverHappens(int seed)
    {
        using var simulation = new ForkLife(seed);
        for (var step = 0; step < Steps; step++)
        {
            simulation.Step();
        }
    }

    /// <summary>
    /// A simulation that never stops for a conflict, or never resolves one badly, proves little. Over the seeds a
    /// pull request runs, every kind of step is taken and every way a command can end is seen.
    /// </summary>
    [TestMethod]
    public void TheSeedsWalkEveryPath()
    {
        var seen = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var seed in Enumerable.Range(1, 40))
        {
            using var simulation = new ForkLife(seed);
            for (var step = 0; step < 30; step++)
            {
                simulation.Step();
            }

            foreach (var line in simulation.Transcript.Where(line => line.Contains(": oxbow ", StringComparison.Ordinal)))
            {
                // "  3: oxbow fold --continue (theirs) -> exit 3, head ..." becomes "fold --continue (theirs) -> exit 3".
                seen.Add(line[(line.IndexOf(": oxbow ", StringComparison.Ordinal) + 8)..line.IndexOf(", head", StringComparison.Ordinal)]);
            }
        }

        string[] expected =
        [
            "fold -> exit 0", "fold -> exit 1", "fold -> exit 3",
            "order -> exit 0", "order -> exit 1", "order -> exit 3",
            "fold --continue (well) -> exit 0", "fold --continue (well) -> exit 3",
            "fold --abort -> exit 0",
            "fold --continue (after git rebase --abort) -> exit 2", "order --continue (after git rebase --abort) -> exit 2",
            "fold (while order is stopped) -> exit 2", "order (while fold is stopped) -> exit 2",
            "fold (uncommitted changes) -> exit 2", "order (uncommitted changes) -> exit 2",
            "fold (a hook refuses the rebase) -> exit 2", "order (a hook refuses the rebase) -> exit 2",
            "fold --continue (nothing in progress) -> exit 2", "order --abort (nothing in progress) -> exit 2",
            "check (no such upstream) -> exit 2", "check -> exit 0", "check -> exit 1", "status -> exit 0", "verify-list -> exit 0",
            "order (again) -> exit 0",
        ];

        // A resolution that takes one side whole and ends with the wrong tree: the branch must be put back.
        Assert.IsTrue(seen.Any(line => line.Contains("--continue (", StringComparison.Ordinal) && line.EndsWith("s) -> exit 2", StringComparison.Ordinal)), string.Join('\n', seen));
        var missing = expected.Except(seen, StringComparer.Ordinal).ToList();
        Assert.IsEmpty(missing, $"Never seen: {string.Join("; ", missing)}.\nSeen:\n{string.Join('\n', seen)}");
    }

    [TestMethod]
    [DataRow(7)]
    [DataRow(23)]
    public void TheSameSeedIsTheSameLife(int seed)
    {
        Assert.AreEqual(Life(seed), Life(seed), "same steps, same exit codes, same commits");

        static string Life(int seed)
        {
            using var simulation = new ForkLife(seed);
            try
            {
                for (var step = 0; step < 20; step++)
                {
                    simulation.Step();
                }
            }
            catch (SimulationException)
            {
                // The invariants are the other test's; this one is about the steps.
            }

            return string.Join('\n', simulation.Transcript);
        }
    }
}
