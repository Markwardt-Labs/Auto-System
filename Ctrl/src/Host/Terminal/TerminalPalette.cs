namespace Markwardt.ControlScript;

/// <summary>
/// Resolves the colors of the emulator (default, the 256 color palette and truecolor) to concrete values of a dark theme.
/// </summary>
internal interface ITerminalPalette
{
    /// <summary>
    /// Gets the color of text that sets no foreground.
    /// </summary>
    TerminalRgb DefaultForeground { get; }

    /// <summary>
    /// Gets the color of cells that set no background.
    /// </summary>
    TerminalRgb DefaultBackground { get; }

    /// <summary>
    /// Resolves a foreground color.
    /// </summary>
    /// <param name="color">The emulator color.</param>
    /// <returns>The concrete color.</returns>
    TerminalRgb Foreground(EmulatorColor color);

    /// <summary>
    /// Resolves a background color.
    /// </summary>
    /// <param name="color">The emulator color.</param>
    /// <returns>The concrete color.</returns>
    TerminalRgb Background(EmulatorColor color);
}

/// <inheritdoc />
internal sealed class TerminalPalette : ITerminalPalette
{
    /// <summary>
    /// Builds the 256 color palette.
    /// </summary>
    public TerminalPalette()
        => colors = BuildColors();

    private readonly TerminalRgb[] colors;

    /// <inheritdoc />
    public TerminalRgb DefaultForeground { get; } = new(0xd4, 0xd4, 0xd4);

    /// <inheritdoc />
    public TerminalRgb DefaultBackground { get; } = new(0x1e, 0x1e, 0x1e);

    /// <inheritdoc />
    public TerminalRgb Foreground(EmulatorColor color)
        => Resolve(color, DefaultForeground);

    /// <inheritdoc />
    public TerminalRgb Background(EmulatorColor color)
        => Resolve(color, DefaultBackground);

    private TerminalRgb Resolve(EmulatorColor color, TerminalRgb fallback)
        => color.Kind switch
        {
            EmulatorColorKind.Palette => colors[color.Index],
            EmulatorColorKind.Rgb => new TerminalRgb(color.R, color.G, color.B),
            _ => fallback,
        };

    private TerminalRgb[] BuildColors()
    {
        TerminalRgb[] built = new TerminalRgb[256];
        uint[] ansi =
        [
            0x000000, 0xcd3131, 0x0dbc79, 0xe5e510, 0x2472c8, 0xbc3fbc, 0x11a8cd, 0xe5e5e5,
            0x666666, 0xf14c4c, 0x23d18b, 0xf5f543, 0x3b8eea, 0xd670d6, 0x29b8db, 0xffffff,
        ];
        for (int index = 0; index < ansi.Length; index++)
        {
            built[index] = new TerminalRgb((byte)(ansi[index] >> 16), (byte)(ansi[index] >> 8), (byte)ansi[index]);
        }

        byte[] levels = [0, 95, 135, 175, 215, 255];
        for (int index = 16; index < 232; index++)
        {
            int cube = index - 16;
            built[index] = new TerminalRgb(levels[cube / 36], levels[cube / 6 % 6], levels[cube % 6]);
        }

        for (int index = 232; index < 256; index++)
        {
            byte level = (byte)(8 + ((index - 232) * 10));
            built[index] = new TerminalRgb(level, level, level);
        }

        return built;
    }
}
