using System.Text.Json;
using Reqnroll;

namespace Oxbow.Tests.Steps;

/// <summary>Runs the command in memory, with an environment and terminal the scenario sets up.</summary>
[Binding]
public sealed class CliSteps(ScenarioRepository repo)
{
    private const char Escape = '\u001b';

    private readonly Dictionary<string, string> _environment = new(StringComparer.Ordinal);
    private bool _errorRedirected;
    private int _exitCode;
    private string _output = "";
    private string _error = "";

    [Given("the environment variable {string} is {string}")]
    public void GivenTheEnvironmentVariableIs(string name, string value) => _environment[name] = value;

    [Given("the error output is redirected")]
    public void GivenTheErrorOutputIsRedirected() => _errorRedirected = true;

    [When("I run {string}")]
    public void WhenIRun(string commandLine) => Run(commandLine);

    // A title has spaces, which a command line split into words cannot carry.
    [When("I run {string} with the title {string}")]
    public void WhenIRunWithTheTitle(string commandLine, string title) => Run(commandLine, "--title", title);

    private void Run(string commandLine, params string[] more)
    {
        string[] words = [.. repo.Expand(commandLine).Split(' ', StringSplitOptions.RemoveEmptyEntries), .. more];
        Assert.AreEqual("oxbow", words[0]);

        using var output = new StringWriter();
        using var error = new StringWriter();
        var terminal = new Terminal(_environment.GetValueOrDefault, OutputRedirected: false, _errorRedirected);
        _exitCode = Cli.Run(words[1..], output, error, terminal);
        _output = output.ToString();
        _error = error.ToString();
    }

    [Then("the exit code is {int}")]
    public void ThenTheExitCodeIs(int exitCode) => Assert.AreEqual(exitCode, _exitCode, _error);

    [Then("the output is the version of the command")]
    public void ThenTheOutputIsTheVersion() => Assert.AreEqual(Cli.Version, _output.Trim());

    [Then("the version starts with {string}")]
    public void ThenTheVersionStartsWith(string prefix) => Assert.StartsWith(prefix, _output.Trim());

    [Then("there is no error output")]
    public void ThenThereIsNoErrorOutput() => Assert.AreEqual("", _error);

    [Then("the output contains {string}")]
    public void ThenTheOutputContains(string text) => Assert.Contains(text, _output);

    [Then("the output is the line {string}")]
    public void ThenTheOutputIsTheLine(string line) => Assert.AreEqual(line, _output.TrimEnd('\r', '\n'));

    [Then("the output does not contain {string}")]
    public void ThenTheOutputDoesNotContain(string text) => Assert.DoesNotContain(text, _output);

    [Then("the JSON output has {string} equal to {string}")]
    public void ThenTheJsonOutputHas(string path, string expected)
    {
        using var document = JsonDocument.Parse(_output);
        var element = document.RootElement;
        foreach (var step in path.Split('.'))
        {
            var bracket = step.IndexOf('[', StringComparison.Ordinal);
            element = element.GetProperty(bracket < 0 ? step : step[..bracket]);
            if (bracket >= 0)
            {
                element = element[int.Parse(step[(bracket + 1)..^1], System.Globalization.CultureInfo.InvariantCulture)];
            }
        }

        Assert.AreEqual(expected, element.ValueKind == JsonValueKind.String ? element.GetString() : element.GetRawText(), _output);
    }

    [Then("the error output contains {string}")]
    public void ThenTheErrorOutputContains(string text) => Assert.Contains(text, Plain(_error));

    [Then("the error output is styled")]
    public void ThenTheErrorOutputIsStyled() => Assert.Contains(Escape, _error, _error);

    [Then("the error output is plain")]
    public void ThenTheErrorOutputIsPlain() => Assert.DoesNotContain(Escape, _error, _error);

    // The text without ANSI escape sequences, so wording can be checked in either style.
    private static string Plain(string text) =>
        System.Text.RegularExpressions.Regex.Replace(text, @"\x1b\[[0-9;]*m", "");
}
