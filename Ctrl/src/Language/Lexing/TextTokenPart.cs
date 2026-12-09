namespace Markwardt.ControlScript;

/// <summary>
/// A run of literal text of a string token, with escapes decoded.
/// </summary>
internal sealed record TextTokenPart : StringTokenPart
{
    /// <summary>
    /// The decoded text.
    /// </summary>
    public required string Text { get; init; }
}
