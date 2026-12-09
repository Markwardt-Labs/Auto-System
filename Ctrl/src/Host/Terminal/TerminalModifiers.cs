namespace Markwardt.ControlScript;

/// <summary>
/// The modifier keys held with a key press, as the bits xterm adds to its modifier parameter.
/// </summary>
[Flags]
internal enum TerminalModifiers
{
    /// <summary>No modifier.</summary>
    None = 0,

    /// <summary>The Shift key.</summary>
    Shift = 1,

    /// <summary>The Alternate key.</summary>
    Alternate = 2,

    /// <summary>The Control key.</summary>
    Control = 4,

    /// <summary>The Super key.</summary>
    Super = 8,
}
