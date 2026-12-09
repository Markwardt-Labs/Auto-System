namespace Markwardt.ControlScript;

/// <summary>
/// Everything a command receives when it runs.
/// </summary>
internal sealed record CommandInvocation
{
    /// <summary>
    /// Gets the parsed arguments.
    /// </summary>
    public required ParsedCommand Arguments { get; init; }

    /// <summary>
    /// Gets the global options.
    /// </summary>
    public required GlobalOptions Options { get; init; }

    /// <summary>
    /// Gets the output format after applying the flag, the <c>CTRL_FORMAT</c> variable and the terminal default.
    /// </summary>
    public required OutputFormat Format { get; init; }

    /// <summary>
    /// Gets the streams.
    /// </summary>
    public required CommandStreams Streams { get; init; }

    /// <summary>
    /// Gets the working directory that relative paths resolve against.
    /// </summary>
    public required string WorkingDirectory { get; init; }

    /// <summary>
    /// Gets the standard output.
    /// </summary>
    public TextWriter Output => Streams.Output;

    /// <summary>
    /// Gets the standard error.
    /// </summary>
    public TextWriter Error => Streams.Error;

    /// <summary>
    /// Resolves a path against the working directory.
    /// </summary>
    /// <param name="path">The path.</param>
    /// <returns>The absolute path.</returns>
    public string Resolve(string path)
        => Path.GetFullPath(path, WorkingDirectory);
}
