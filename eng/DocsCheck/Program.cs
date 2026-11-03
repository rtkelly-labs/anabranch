namespace DocsCheck;

internal static class Program
{
    // dotnet run --project eng/DocsCheck [-- <repository root>]
    private static int Main(string[] args)
    {
        var root = Path.GetFullPath(args.Length > 0 ? args[0] : Directory.GetCurrentDirectory());
        var findings = Checker.Check(root, AppContext.BaseDirectory);
        var annotate = Environment.GetEnvironmentVariable("GITHUB_ACTIONS") == "true";

        foreach (var finding in findings)
        {
            Console.Error.WriteLine(finding);
            if (annotate)
            {
                Console.WriteLine($"::error file={finding.Path},line={finding.Line}::{finding.Message}");
            }
        }

        Console.WriteLine(findings.Count == 0 ? "Documents are fine." : $"{findings.Count} problem(s) in the documents.");
        return findings.Count == 0 ? 0 : 1;
    }
}
