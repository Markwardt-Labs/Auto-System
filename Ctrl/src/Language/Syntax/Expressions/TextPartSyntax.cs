namespace Markwardt.ControlScript;

/// <summary>
/// A run of literal text inside a string or command literal, with escapes decoded.
/// </summary>
internal sealed record TextPartSyntax : StringPartSyntax
{
    /// <summary>
    /// The decoded text.
    /// </summary>
    public required string Text { get; init; }
}
