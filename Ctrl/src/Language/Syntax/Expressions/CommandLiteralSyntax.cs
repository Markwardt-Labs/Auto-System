namespace Markwardt.ControlScript;

/// <summary>
/// A command literal written between backticks.
/// </summary>
internal sealed record CommandLiteralSyntax : LiteralSyntax
{
    /// <summary>
    /// The text and interpolation parts in order.
    /// </summary>
    public required IReadOnlyList<StringPartSyntax> Parts { get; init; }
}
