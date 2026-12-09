namespace Markwardt.ControlScript;

/// <summary>
/// The shape of a command: its name, flags and positional arguments.
/// </summary>
internal sealed record CommandSpec
{
    /// <summary>
    /// Gets the command name.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// Gets the usage line without the leading <c>ctrl</c>.
    /// </summary>
    public required string Usage { get; init; }

    /// <summary>
    /// Gets the one-line summary for the help text.
    /// </summary>
    public required string Summary { get; init; }

    /// <summary>
    /// Gets the flags of the command, besides the global ones.
    /// </summary>
    public IReadOnlyList<FlagSpec> Flags { get; init; } = [];

    /// <summary>
    /// Gets the fewest positional arguments.
    /// </summary>
    public int MinimumPositionals { get; init; }

    /// <summary>
    /// Gets the most positional arguments, or null for any number.
    /// </summary>
    public int? MaximumPositionals { get; init; }

    /// <summary>
    /// Gets a value indicating whether everything after the first positional argument is passed through untouched, as the arguments of a script after its file.
    /// </summary>
    public bool PassThroughAfterFirst { get; init; }
}
