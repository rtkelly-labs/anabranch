namespace Oxbow.Tests;

[TestClass]
public sealed class CliTests
{
    [TestMethod]
    public void VersionPrintsTheVersionOfTheCommand()
    {
        var (exitCode, output, error) = Run("--version");

        Assert.AreEqual(0, exitCode);
        Assert.AreEqual(Cli.Version, output.Trim());
        Assert.StartsWith("0.0.1", output);
        Assert.AreEqual(string.Empty, error);
    }

    [TestMethod]
    public void NoArgumentsShowsTheHelp()
    {
        var (exitCode, output, _) = Run();

        Assert.AreEqual(0, exitCode);
        Assert.Contains("--version", output);
    }

    [TestMethod]
    public void AnUnknownCommandFails()
    {
        var (exitCode, _, error) = Run("rebaseline");

        Assert.AreNotEqual(0, exitCode);
        Assert.Contains("rebaseline", error);
    }

    private static (int ExitCode, string Output, string Error) Run(params string[] args)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        var exitCode = Cli.Run(args, output, error);
        return (exitCode, output.ToString(), error.ToString());
    }
}
