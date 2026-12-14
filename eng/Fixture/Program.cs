using System.Text.Json;
using Oxbow.Core;
using Oxbow.Fixture;

// Builds the fixture project's branches in a new repository, and says whether they are the pinned commits.
//   dotnet run --project eng/Fixture -- <directory>
#pragma warning disable RS0030 // This tool's Program is its composition root: it writes to the console.
if (args.Length != 1)
{
    Console.Error.WriteLine("usage: Oxbow.Fixture <directory that does not exist yet>");
    return 2;
}

try
{
    var built = FixtureProject.Build(args[0]).Branches();
    var pinned = FixturePins.Load();
    var wrong = 0;
    foreach (var (name, commit) in built.OrderBy(branch => branch.Key, StringComparer.Ordinal))
    {
        var pin = pinned.Branches.FirstOrDefault(branch => branch.Name == name)?.Commit;
        var verdict = pin == commit ? "pinned" : pin is null ? "NOT PINNED" : $"PINNED AS {pin}";
        wrong += pin == commit ? 0 : 1;
        Console.WriteLine($"{commit} {name} ({verdict})");
    }

    wrong += pinned.Branches.Count(branch => !built.ContainsKey(branch.Name));
    Console.WriteLine(wrong == 0 ? "The fixture is the pinned one." : $"{wrong} branch(es) differ from fixture.json.");
    return wrong == 0 ? 0 : 1;
}
catch (Exception e) when (e is OxbowException or IOException or JsonException)
{
    Console.Error.WriteLine(e.Message);
    return 2;
}
