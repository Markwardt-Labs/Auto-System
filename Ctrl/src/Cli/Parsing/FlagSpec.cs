namespace Markwardt.ControlScript;

/// <summary>
/// One flag of a command.
/// </summary>
internal sealed record FlagSpec
{
    /// <summary>
    /// Gets the long name without the leading dashes.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// Gets the one-letter short name, or null.
    /// </summary>
    public char? Short { get; init; }

    /// <summary>
    /// Gets a value indicating whether the flag takes a value.
    /// </summary>
    public bool TakesValue { get; init; }

    /// <summary>
    /// Gets a value indicating whether the flag may be given more than once.
    /// </summary>
    public bool Repeatable { get; init; }

    /// <summary>
    /// Gets the one-line description for the help text.
    /// </summary>
    public string Description { get; init; } = string.Empty;
}
