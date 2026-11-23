namespace Oxbow;

internal static class Program
{
#pragma warning disable RS0030 // The entry point hands the real streams to Cli.
    private static int Main(string[] args) => Cli.Run(args, Console.Out, Console.Error, Terminal.Current);
#pragma warning restore RS0030
}
