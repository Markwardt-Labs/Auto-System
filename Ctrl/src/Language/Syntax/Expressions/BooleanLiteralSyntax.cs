namespace Markwardt.ControlScript;

/// <summary>
/// A `true` or `false` literal.
/// </summary>
internal sealed record BooleanLiteralSyntax : LiteralSyntax
{
    /// <summary>
    /// The value.
    /// </summary>
    public required bool Value { get; init; }
}
