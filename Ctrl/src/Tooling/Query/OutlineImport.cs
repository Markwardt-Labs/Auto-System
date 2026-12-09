namespace Markwardt.ControlScript;

/// <summary>
/// One import of a file with the names it brings in.
/// </summary>
internal sealed record OutlineImport
{
    /// <summary>
    /// Gets the import path as written.
    /// </summary>
    public required string Path { get; init; }

    /// <summary>
    /// Gets the namespace alias, or null.
    /// </summary>
    public string? Alias { get; init; }

    /// <summary>
    /// Gets a value indicating whether the import requests the type styles of the module with <c>import styles from</c>, which adds no names.
    /// </summary>
    public bool IsStyleRequest { get; init; }

    /// <summary>
    /// Gets the names the import adds to the module, so that a collision is visible.
    /// </summary>
    public required IReadOnlyList<string> Names { get; init; }

    /// <summary>
    /// Gets the line of the import.
    /// </summary>
    public required int Line { get; init; }

    /// <summary>
    /// Gets a value indicating whether the module was found.
    /// </summary>
    public required bool Resolved { get; init; }
}
