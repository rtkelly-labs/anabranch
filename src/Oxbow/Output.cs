using Spectre.Console;

namespace Oxbow;

/// <summary>How a stream is written: styled for a person at a terminal, or plain for agents, CI and pipes.</summary>
internal enum OutputStyle
{
    Rich,
    Plain,
}

/// <summary>Where the command is running: its environment, and whether each stream is redirected.</summary>
internal sealed record Terminal(Func<string, string?> Environment, bool OutputRedirected, bool ErrorRedirected)
{
#pragma warning disable RS0030 // The composition root asks the real console whether it is redirected.
    public static Terminal Current { get; } = new(
        System.Environment.GetEnvironmentVariable,
        Console.IsOutputRedirected,
        Console.IsErrorRedirected);
#pragma warning restore RS0030
}

/// <summary>Chooses the output style and creates the consoles that write in it (decision 23).</summary>
internal static class Output
{
    // There is no single standard yet. AI_AGENT (Vercel's detect-agent) and AGENT (proposed for agents.md) name
    // any agent; the rest are set by particular tools.
    private static readonly string[] AgentVariables =
        ["AI_AGENT", "AGENT", "CLAUDECODE", "GEMINI_CLI", "CODEX_SANDBOX", "CODEX_THREAD_ID", "CURSOR_AGENT"];

    /// <summary>
    /// <c>--plain</c> or <c>--rich</c> decide if given. Otherwise output is plain under an agent, in CI, with
    /// <c>NO_COLOR</c> or <c>TERM=dumb</c>, or when the stream is redirected, and rich at a terminal.
    /// </summary>
    public static OutputStyle Choose(bool plain, bool rich, Func<string, string?> environment, bool redirected)
    {
        if (plain)
        {
            return OutputStyle.Plain;
        }

        if (rich)
        {
            return OutputStyle.Rich;
        }

        var quiet = AgentVariables.Any(name => IsSet(environment(name)))
            || IsSet(environment("CI"))
            || !string.IsNullOrEmpty(environment("NO_COLOR"))
            || string.Equals(environment("TERM"), "dumb", StringComparison.Ordinal)
            || redirected;
        return quiet ? OutputStyle.Plain : OutputStyle.Rich;
    }

    // Plain output is read by agents and scripts, so a line is never wrapped. Spectre wraps at the console's width,
    // which is 80 for a writer that is not a terminal.
    private const int Unwrapped = short.MaxValue;

    private const int Unmeasured = 80;

    public static IAnsiConsole Console(TextWriter writer, OutputStyle style)
    {
        var console = Create(writer, style);
        if (style == OutputStyle.Plain)
        {
            console.Profile.Width = Unwrapped;
        }
        else if (console.Profile.Width <= 0)
        {
            // With no terminal to measure (TERM=linux and a redirected stream), the width is -1 and Spectre
            // would write nothing at all.
            console.Profile.Width = Unmeasured;
        }

        return console;
    }

#pragma warning disable RS0030 // Output is where consoles are made; Create writes to the writer given, not the real console.
    private static IAnsiConsole Create(TextWriter writer, OutputStyle style) =>
        AnsiConsole.Create(new AnsiConsoleSettings
        {
            Ansi = style == OutputStyle.Plain ? AnsiSupport.No : AnsiSupport.Yes,
            ColorSystem = style == OutputStyle.Plain ? ColorSystemSupport.NoColors : ColorSystemSupport.Standard,
            Interactive = style == OutputStyle.Plain ? InteractionSupport.No : InteractionSupport.Detect,
            Out = new AnsiConsoleOutput(writer),

            // Spectre's CI enrichers turn ANSI back on under GitHub Actions and others; Choose has decided already.
            Enrichment = new ProfileEnrichment { UseDefaultEnrichers = false },
        });
#pragma warning restore RS0030

    private static bool IsSet(string? value) =>
        !string.IsNullOrEmpty(value)
        && value != "0"
        && !string.Equals(value, "false", StringComparison.OrdinalIgnoreCase);
}
