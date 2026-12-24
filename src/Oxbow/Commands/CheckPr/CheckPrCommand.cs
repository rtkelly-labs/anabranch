using DotMake.CommandLine;
using Oxbow.Core;
using Oxbow.Core.Git;
using Oxbow.Core.Stack;
using Spectre.Console;

namespace Oxbow.Commands.CheckPr;

/// <summary>
/// <c>oxbow check-pr</c>: checks a pull request into the stack. It is squash-merged, so its title becomes the
/// commit's subject; <c>oxbow check</c> proves the stack once it has landed.
/// </summary>
[CliCommand(
    Name = "check-pr",
    Description = "Check a pull request into the stack: its title names a change, and a new change brings its record.",
    Parent = typeof(OxbowCommand))]
internal sealed class CheckPrCommand
{
    /// <summary>The root, bound by DotMake: the output options and the terminal.</summary>
    public OxbowCommand Root { get; set; } = null!;

    [CliOption(Description = "The fork's working tree. Defaults to the current directory.")]
    public string Repo { get; set; } = ".";

    [CliOption(
        Description = "The word that starts each change's subject, as in <prefix>(<slug>): <title>.",
        Required = true)]
    public string Prefix { get; set; } = "";

    [CliOption(Description = "The pull request's title, which becomes the squash commit's subject.", Required = true)]
    public string Title { get; set; } = "";

    [CliOption(Description = "The commit the pull request is made against: the stack's head.", Required = true)]
    public string Base { get; set; } = "";

    [CliOption(Description = "The pull request's head. Defaults to HEAD.")]
    public string Head { get; set; } = "HEAD";

    [CliOption(Description = "Write the result as JSON, for scripts and agents.")]
    public bool Json { get; set; }

    public int Run(CliContext context)
    {
        IReadOnlyList<Finding> findings;
        try
        {
            var git = new GitRepository(Repo);
            var head = git.Resolve(Head);
            var from = git.Run("merge-base", git.Resolve(Base), head);
            var changed = git.Lines("-c", "core.quotePath=false", "diff", "--no-renames", "--name-only", from, head);
            findings = PullRequestRules.Check(
                new StackSettings("", Prefix),
                Title,
                changed,
                path => git.TryRun("cat-file", "blob", $"{head}:{path}") is { ExitCode: 0 } blob ? blob.Output : null);
        }
        catch (Exception e) when (e is OxbowException or GitException)
        {
            Root.ErrorConsole(context).MarkupLineInterpolated($"[red]error:[/] {e.Message}");
            return ExitCode.CouldNotRun;
        }

        var ok = findings.Count == 0;
        if (Json)
        {
            JsonOutput.Write(context.Output, json =>
            {
                json.WriteStartObject();
                json.WriteBoolean("ok", ok);
                json.WriteString("title", Title);
                json.WriteFindings(findings);
                json.WriteEndObject();
            });
            return ok ? ExitCode.Ok : ExitCode.Problems;
        }

        var console = Root.OutputConsole(context);
        foreach (var finding in findings)
        {
            console.MarkupLineInterpolated($"[red]problem[/] [[{finding.Code}]] {finding.Message}");
        }

        if (ok)
        {
            console.MarkupLineInterpolated($"[green]ok:[/] '{Title}'");
        }

        return ok ? ExitCode.Ok : ExitCode.Problems;
    }
}
