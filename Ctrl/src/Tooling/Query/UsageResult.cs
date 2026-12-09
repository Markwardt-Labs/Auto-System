namespace Markwardt.ControlScript;

/// <summary>
/// Every place a name is declared and used across a file and the files that import it.
/// </summary>
internal sealed record UsageResult
{
    /// <summary>
    /// Gets a value indicating whether the name was found.
    /// </summary>
    public required bool Found { get; init; }

    /// <summary>
    /// Gets the qualified name that was searched for.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// Gets what the name declares, such as <c>function</c> or <c>State</c>.
    /// </summary>
    public string? Kind { get; init; }

    /// <summary>
    /// Gets the places, sorted by file and position.
    /// </summary>
    public IReadOnlyList<UsageInfo> Usages { get; init; } = [];

    /// <summary>
    /// Gets the names closest to the one that was not found.
    /// </summary>
    public IReadOnlyList<string> Candidates { get; init; } = [];

    /// <summary>
    /// Gets places where a member or argument of the same name is used on a value whose type the analyzer could not determine, which might also be uses.
    /// </summary>
    public IReadOnlyList<UsageInfo> Uncertain { get; init; } = [];

    /// <summary>
    /// Gets the files that could not be analyzed because they have syntax errors, so their uses are not listed.
    /// </summary>
    public IReadOnlyList<string> Skipped { get; init; } = [];
}
