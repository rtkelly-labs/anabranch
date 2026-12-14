using System.Diagnostics;
using Oxbow.Core;

namespace Oxbow.Commands.Verify;

/// <summary>Runs the fork's own test command in a working tree: the one process Oxbow starts that is not git.</summary>
internal static class TestCommand
{
    /// <summary>
    /// Runs the command and returns its exit code. What it prints goes to <paramref name="log"/>, so the command's
    /// own output stays the result.
    /// </summary>
    public static int Run(IReadOnlyList<string> command, string directory, TextWriter log)
    {
#pragma warning disable RS0030 // Proving a change runs the fork's tests, which only the fork knows how to run.
        var start = new ProcessStartInfo(command[0])
        {
            WorkingDirectory = directory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        foreach (var arg in command.Skip(1))
        {
            start.ArgumentList.Add(arg);
        }

        try
        {
            using var process = new Process { StartInfo = start };
            var gate = new object();
            void Forward(object sender, DataReceivedEventArgs line)
            {
                if (line.Data != null)
                {
                    lock (gate)
                    {
                        log.WriteLine(line.Data);
                    }
                }
            }

            process.OutputDataReceived += Forward;
            process.ErrorDataReceived += Forward;
            process.Start();
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
            process.WaitForExit();
            return process.ExitCode;
        }
        catch (System.ComponentModel.Win32Exception e)
        {
            throw new OxbowException($"cannot run the test command '{command[0]}': {e.Message}");
        }
#pragma warning restore RS0030
    }
}
