using Oxbow.Core;

namespace Oxbow.Commands;

/// <summary>How git runs this same <c>oxbow</c>, as the merge driver during a rewrite.</summary>
internal static class OxbowProcess
{
    /// <summary>
    /// The native binary or dotnet tool shim directly, or <c>oxbow.dll</c> through <c>dotnet</c> when it is hosted
    /// (<c>dotnet run</c>, and the tests).
    /// </summary>
    public static List<string> Command()
    {
        var process = Environment.ProcessPath;
        if (process != null && Path.GetFileNameWithoutExtension(process) == "oxbow")
        {
            return [process];
        }

        var dll = Path.Combine(AppContext.BaseDirectory, "oxbow.dll");
        if (!File.Exists(dll))
        {
            throw new OxbowException($"cannot find the oxbow command to run as the merge driver (looked for {dll})");
        }

        return [process != null && Path.GetFileNameWithoutExtension(process) == "dotnet" ? process : "dotnet", dll];
    }
}
