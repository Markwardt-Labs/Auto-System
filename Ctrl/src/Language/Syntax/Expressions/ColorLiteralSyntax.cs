namespace Markwardt.ControlScript;

/// <summary>
/// A color literal such as `#3b82f6`.
/// </summary>
internal sealed record ColorLiteralSyntax : LiteralSyntax
{
    /// <summary>
    /// The red channel.
    /// </summary>
    public required byte Red { get; init; }

    /// <summary>
    /// The green channel.
    /// </summary>
    public required byte Green { get; init; }

    /// <summary>
    /// The blue channel.
    /// </summary>
    public required byte Blue { get; init; }

    /// <summary>
    /// The alpha channel, 255 when not written.
    /// </summary>
    public required byte Alpha { get; init; }
}
