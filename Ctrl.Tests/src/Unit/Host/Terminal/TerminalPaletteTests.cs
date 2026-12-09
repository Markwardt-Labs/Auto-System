namespace Markwardt.ControlScript.Tests;

public sealed class TerminalPaletteTests
{
    private readonly TerminalPalette palette = new();

    [Fact]
    public void DefaultsAreTheDarkTheme()
    {
        Assert.Equal(new TerminalRgb(0x1e, 0x1e, 0x1e), palette.DefaultBackground);
        Assert.Equal(new TerminalRgb(0xd4, 0xd4, 0xd4), palette.DefaultForeground);
        Assert.Equal(palette.DefaultForeground, palette.Foreground(EmulatorColor.Default));
        Assert.Equal(palette.DefaultBackground, palette.Background(EmulatorColor.Default));
    }

    [Theory]
    [InlineData(0, 0x00, 0x00, 0x00)]
    [InlineData(1, 0xcd, 0x31, 0x31)]
    [InlineData(2, 0x0d, 0xbc, 0x79)]
    [InlineData(4, 0x24, 0x72, 0xc8)]
    [InlineData(7, 0xe5, 0xe5, 0xe5)]
    [InlineData(8, 0x66, 0x66, 0x66)]
    [InlineData(9, 0xf1, 0x4c, 0x4c)]
    [InlineData(15, 0xff, 0xff, 0xff)]
    public void AnsiColorsAreResolved(int index, int red, int green, int blue)
        => Assert.Equal(new TerminalRgb((byte)red, (byte)green, (byte)blue), palette.Foreground(EmulatorColor.Palette((byte)index)));

    [Theory]
    [InlineData(16, 0, 0, 0)]
    [InlineData(17, 0, 0, 95)]
    [InlineData(21, 0, 0, 255)]
    [InlineData(46, 0, 255, 0)]
    [InlineData(196, 255, 0, 0)]
    [InlineData(231, 255, 255, 255)]
    [InlineData(67, 95, 135, 175)]
    public void TheColorCubeUsesTheXtermLevels(int index, int red, int green, int blue)
        => Assert.Equal(new TerminalRgb((byte)red, (byte)green, (byte)blue), palette.Background(EmulatorColor.Palette((byte)index)));

    [Theory]
    [InlineData(232, 8)]
    [InlineData(244, 128)]
    [InlineData(255, 238)]
    public void TheGrayRampStartsAtEightAndStepsByTen(int index, int level)
        => Assert.Equal(new TerminalRgb((byte)level, (byte)level, (byte)level), palette.Foreground(EmulatorColor.Palette((byte)index)));

    [Fact]
    public void TruecolorPassesThrough()
        => Assert.Equal(new TerminalRgb(1, 2, 3), palette.Foreground(EmulatorColor.Rgb(1, 2, 3)));
}
