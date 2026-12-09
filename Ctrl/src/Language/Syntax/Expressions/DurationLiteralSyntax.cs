namespace Markwardt.ControlScript;

/// <summary>
/// A duration literal such as `250Milliseconds`.
/// </summary>
internal sealed record DurationLiteralSyntax : LiteralSyntax
{
    /// <summary>
    /// The number before the unit.
    /// </summary>
    public required decimal Amount { get; init; }

    /// <summary>
    /// The unit.
    /// </summary>
    public required DurationUnit Unit { get; init; }
}
