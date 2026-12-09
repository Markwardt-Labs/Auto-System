namespace Markwardt.ControlScript;

/// <summary>
/// Where a program run shows its output.
/// </summary>
internal sealed record ProgramTerminal
{
    /// <summary>
    /// Gets standard output, which receives what the script prints.
    /// </summary>
    public required TextWriter Output { get; init; }

    /// <summary>
    /// Gets standard error, which receives errors, warnings, other log entries and the diagnostics of a refused file.
    /// </summary>
    public required TextWriter Error { get; init; }

    /// <summary>
    /// Gets the format diagnostics are rendered in.
    /// </summary>
    public required OutputFormat Format { get; init; }
}
