namespace Markwardt.ControlScript;

/// <summary>
/// The <c>ctrl</c> command line entry point.
/// </summary>
internal static class Program
{
    /// <summary>
    /// Runs the command line against the given arguments and waits for it, with the real standard error and input.
    /// </summary>
    /// <param name="args">The command line arguments.</param>
    /// <param name="output">The writer receiving standard output.</param>
    /// <returns>The process exit code.</returns>
    internal static int Run(string[] args, TextWriter output)
        => Execute(args, new CommandStreams { Output = output, Error = Console.Error, Input = Console.In }).AsTask().GetAwaiter().GetResult();

    /// <summary>
    /// Runs the command line on the given streams.
    /// </summary>
    /// <param name="args">The command line arguments.</param>
    /// <param name="streams">The streams.</param>
    /// <param name="cancellation">Cancelled on interruption.</param>
    /// <returns>The process exit code.</returns>
    internal static ValueTask<int> Execute(string[] args, CommandStreams streams, CancellationToken cancellation = default)
        => new ICommandLine.Factory().Create(GetVersion()).Run(args, streams, cancellation);

    /// <summary>
    /// Gets the product version without build metadata.
    /// </summary>
    /// <returns>The version text.</returns>
    internal static string GetVersion()
        => (typeof(Program).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0").Split('+')[0];

    private static async Task<int> Main(string[] args)
        => await Execute(args, new CommandStreams
        {
            Output = Console.Out,
            Error = Console.Error,
            Input = Console.In,
            InputBytes = Console.IsInputRedirected ? Console.OpenStandardInput() : null,
            InputEncoding = Console.IsInputRedirected ? Console.InputEncoding : Encoding.UTF8,
            OutputIsTerminal = !Console.IsOutputRedirected,
        });
}
