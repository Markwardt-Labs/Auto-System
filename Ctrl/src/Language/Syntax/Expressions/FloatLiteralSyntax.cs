namespace Markwardt.ControlScript;

/// <summary>
/// A floating point literal.
/// </summary>
internal sealed record FloatLiteralSyntax : LiteralSyntax
{
    /// <summary>
    /// The value.
    /// </summary>
    public required double Value { get; init; }
}
