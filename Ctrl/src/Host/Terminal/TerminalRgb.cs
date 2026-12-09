namespace Markwardt.ControlScript;

/// <summary>
/// A resolved opaque color of a terminal cell.
/// </summary>
/// <param name="Red">The red channel.</param>
/// <param name="Green">The green channel.</param>
/// <param name="Blue">The blue channel.</param>
internal readonly record struct TerminalRgb(byte Red, byte Green, byte Blue);
