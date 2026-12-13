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
    /// Gets the bytes of standard input when it is a pipe or a file, which hand over what is ready without waiting for more, or <see langword="null" /> when it is a terminal.
    /// </summary>
    public Stream? InputBytes { get; init; }

    /// <summary>
    /// Gets the encoding of <see cref="InputBytes"/>.
    /// </summary>
    public Encoding InputEncoding { get; init; } = Encoding.UTF8;

    /// <summary>
    /// Gets a value indicating whether standard output is a terminal, which makes <c>human</c> the default format.
    /// </summary>
    public bool OutputIsTerminal { get; init; }
}
