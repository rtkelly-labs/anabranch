using DotMake.CommandLine;
using Oxbow.Core;
using Oxbow.Core.Git;
using Oxbow.Core.Proving;
using Spectre.Console;

namespace Oxbow.Commands.Verify;

/// <summary>
/// <c>oxbow verify</c>: proves code changes one at a time, each on its own, with the fork's test command.
/// </summary>
[CliCommand(
    Name = "verify",
    Description = "Prove code changes on their own: the tests pass with a change, and fail without its code.",
    Parent = typeof(OxbowCommand))]
internal sealed class VerifyCommand : StackCommand
{
    [CliOption(Description = "A change to prove, by slug. Repeat it for several.", Required = false)]
    public string[] Change { get; set; } = [];

    [CliOption(Description = "Prove every code change in the stack.")]
    public bool All { get; set; }

    [CliOption(Description = "List the code changes as a JSON array, for a CI matrix, and prove nothing.")]
    public bool List { get; set; }

    [CliOption(
        Description = "A directory of tests. A change's files outside these are its code, which the tests must fail without. Repeat it for several.",
        Required = false)]
    public string[] Tests { get; set; } = [];

    [CliArgument(
        Description = "The fork's test command, after --. It runs in a working tree of the change and passes by exiting 0.",
        Required = false)]
    public string[] Command { get; set; } = [];

    public int Run(CliContext context)
    {
        var errors = Root.ErrorConsole(context);
        if (Problems().ToList() is { Count: > 0 } problems)
        {
            foreach (var problem in problems)
            {
                errors.MarkupLineInterpolated($"[red]error:[/] {problem}");
            }

            return ExitCode.CouldNotRun;
        }

        if (Load(context) is not { } snapshot)
        {
            return ExitCode.CouldNotRun;
        }

        var code = Core.Proving.Verify.CodeChanges(snapshot);
        if (List)
        {
            JsonOutput.Write(context.Output, json =>
            {
                json.WriteStartArray();
                foreach (var slug in code)
                {
                    json.WriteStringValue(slug);
                }

                json.WriteEndArray();
            });
            return ExitCode.Ok;
        }

        var console = Root.OutputConsole(context);
        var results = new List<VerifyResult>();
        try
        {
            var options = new VerifyOptions(
                Tests,
                directory => TestCommand.Run(Command, directory, context.Error),
                Path.GetTempPath());
            var git = new GitRepository(Repo);
            foreach (var slug in All ? code : Change)
            {
                var result = Core.Proving.Verify.Run(git, snapshot, slug, options);
                results.Add(result);
                if (!Json)
                {
                    var colour = result.Ok ? "green" : "red";
                    console.MarkupLineInterpolated(
                        $"[{colour}]{Name(result.Outcome)}[/] {snapshot.Settings.Prefix}({result.Slug}): {result.Detail}");
                }
            }
        }
        catch (Exception e) when (e is OxbowException or GitException)
        {
            errors.MarkupLineInterpolated($"[red]error:[/] {e.Message}");
            return ExitCode.CouldNotRun;
        }

        var ok = results.All(result => result.Ok);
        if (Json)
        {
            JsonOutput.Write(context.Output, json =>
            {
                json.WriteStartObject();
                json.WriteBoolean("ok", ok);
                json.WriteStartArray("changes");
                foreach (var result in results)
                {
                    json.WriteStartObject();
                    json.WriteString("slug", result.Slug);
                    json.WriteString("outcome", Name(result.Outcome));
                    json.WriteBoolean("ok", result.Ok);
                    json.WriteString("detail", result.Detail);
                    json.WriteEndObject();
                }

                json.WriteEndArray();
                json.WriteEndObject();
            });
        }

        return ok ? ExitCode.Ok : ExitCode.Problems;
    }

    private IEnumerable<string> Problems()
    {
        if (List)
        {
            yield break;
        }

        if (All == (Change.Length > 0))
        {
            yield return "name the changes to prove with --change, or prove them all with --all (--list names them).";
        }

        if (Command.Length == 0)
        {
            yield return "give the fork's test command after --, as in: oxbow verify --all … -- dotnet test.";
        }
    }

    private static string Name(VerifyOutcome outcome) => outcome switch
    {
        VerifyOutcome.Proven => "proven",
        VerifyOutcome.Passes => "passes",
        VerifyOutcome.DoesNotApply => "does-not-apply",
        VerifyOutcome.Fails => "fails",
        _ => "untested",
    };
}
