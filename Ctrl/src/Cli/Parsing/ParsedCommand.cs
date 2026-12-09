namespace Markwardt.ControlScript;

/// <summary>
/// The result of parsing the arguments of one command.
/// </summary>
internal sealed record ParsedCommand
{
    /// <summary>
    /// Gets the positional arguments.
    /// </summary>
    public required IReadOnlyList<string> Positionals { get; init; }

    /// <summary>
    /// Gets the flags that were given, by long name, with every value (empty for a switch).
    /// </summary>
    public required IReadOnlyDictionary<string, IReadOnlyList<string>> Flags { get; init; }

    /// <summary>
    /// Gets the arguments after the first positional one, for commands that pass them through.
    /// </summary>
    public IReadOnlyList<string> Rest { get; init; } = [];

    /// <summary>
    /// Checks whether a flag was given.
    /// </summary>
    /// <param name="name">The long name.</param>
    /// <returns>Whether the flag is present.</returns>
    public bool Has(string name)
        => Flags.ContainsKey(name);

    /// <summary>
    /// Gets the last value of a flag.
    /// </summary>
    /// <param name="name">The long name.</param>
    /// <returns>The value, or null when the flag is absent or a switch.</returns>
    public string? Value(string name)
        => Flags.TryGetValue(name, out IReadOnlyList<string>? values) && values.Count > 0 ? values[^1] : null;

    /// <summary>
    /// Gets every value of a repeatable flag.
    /// </summary>
    /// <param name="name">The long name.</param>
    /// <returns>The values, empty when absent.</returns>
    public IReadOnlyList<string> Values(string name)
        => Flags.TryGetValue(name, out IReadOnlyList<string>? values) ? values : [];
}
