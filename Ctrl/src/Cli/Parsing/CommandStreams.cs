namespace Markwardt.ControlScript;

/// <summary>
/// The standard streams a command line run reads and writes.
/// </summary>
internal sealed record CommandStreams
{
    /// <summary>
    /// Gets the standard output.
    /// </summary>
    public required TextWriter Output { get; init; }

    /// <summary>
    /// Gets the standard error.
    /// </summary>
    public required TextWriter Error { get; init; }

    /// <summary>
    /// Gets the standard input.
    /// </summary>
    public required TextReader Input { get; init; }

    /// <summary>
    /// Gets a value indicating whether standard output is a terminal, which makes <c>human</c> the default format.
    /// </summary>
    public bool OutputIsTerminal { get; init; }
}
