namespace Markwardt.ControlScript;

/// <summary>
/// A record pattern such as `TodoItem(Done: true)`.
/// </summary>
internal sealed record RecordPatternSyntax : PatternSyntax
{
    /// <summary>
    /// The record name.
    /// </summary>
    public required string TypeName { get; init; }

    /// <summary>
    /// The field entries.
    /// </summary>
    public required IReadOnlyList<PatternEntrySyntax> Entries { get; init; }
}
