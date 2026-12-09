namespace Markwardt.ControlScript;

/// <summary>
/// An integer literal.
/// </summary>
internal sealed record IntegerLiteralSyntax : LiteralSyntax
{
    /// <summary>
    /// The value.
    /// </summary>
    public required long Value { get; init; }
}
