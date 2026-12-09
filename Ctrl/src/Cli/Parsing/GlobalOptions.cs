namespace Markwardt.ControlScript;

/// <summary>
/// The options every command accepts.
/// </summary>
internal sealed record GlobalOptions
{
    /// <summary>
    /// Gets the runtime name.
    /// </summary>
    public string Runtime { get; init; } = "default";

    /// <summary>
    /// Gets the requested output format, or null for the default of the stream.
    /// </summary>
    public OutputFormat? Format { get; init; }

    /// <summary>
    /// Gets a value indicating whether storage of the default runtime is used.
    /// </summary>
    public bool SharedStorage { get; init; }
}
