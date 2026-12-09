namespace Markwardt.ControlScript.Tests;

public sealed class TerminalKeyEncoderTests
{
    private readonly TerminalKeyEncoder encoder = new();

    private string Encode(string? key, TerminalModifiers modifiers = TerminalModifiers.None, string? text = null, bool application = false)
        => Encoding.UTF8.GetString(encoder.Encode(key, modifiers, text, application).Span);

    [Theory]
    [InlineData("Enter", "\r")]
    [InlineData("Tab", "\t")]
    [InlineData("Escape", "\u001b")]
    [InlineData("Backspace", "\u007f")]
    [InlineData("Space", " ")]
    [InlineData("Up", "\u001b[A")]
    [InlineData("Down", "\u001b[B")]
    [InlineData("Right", "\u001b[C")]
    [InlineData("Left", "\u001b[D")]
    [InlineData("Home", "\u001b[H")]
    [InlineData("End", "\u001b[F")]
    [InlineData("Insert", "\u001b[2~")]
    [InlineData("Delete", "\u001b[3~")]
    [InlineData("PageUp", "\u001b[5~")]
    [InlineData("PageDown", "\u001b[6~")]
    [InlineData("F1", "\u001bOP")]
    [InlineData("F2", "\u001bOQ")]
    [InlineData("F3", "\u001bOR")]
    [InlineData("F4", "\u001bOS")]
    [InlineData("F5", "\u001b[15~")]
    [InlineData("F6", "\u001b[17~")]
    [InlineData("F7", "\u001b[18~")]
    [InlineData("F8", "\u001b[19~")]
    [InlineData("F9", "\u001b[20~")]
    [InlineData("F10", "\u001b[21~")]
    [InlineData("F11", "\u001b[23~")]
    [InlineData("F12", "\u001b[24~")]
    public void PlainKeysEncodeAsXterm(string key, string expected)
        => Assert.Equal(expected, Encode(key));

    [Theory]
    [InlineData("Up", "\u001bOA")]
    [InlineData("Down", "\u001bOB")]
    [InlineData("Right", "\u001bOC")]
    [InlineData("Left", "\u001bOD")]
    [InlineData("Home", "\u001bOH")]
    [InlineData("End", "\u001bOF")]
    public void ApplicationCursorKeysUseTheSs3Form(string key, string expected)
        => Assert.Equal(expected, Encode(key, application: true));

    [Fact]
    public void ApplicationModeDoesNotAffectKeysOtherThanCursorKeys()
    {
        Assert.Equal("\u001b[3~", Encode("Delete", application: true));
        Assert.Equal("\u001b[5~", Encode("PageUp", application: true));
        Assert.Equal("\r", Encode("Enter", application: true));
    }

    [Theory]
    [InlineData("Up", (int)(TerminalModifiers.Shift), "\u001b[1;2A")]
    [InlineData("Up", (int)(TerminalModifiers.Alternate), "\u001b[1;3A")]
    [InlineData("Left", (int)(TerminalModifiers.Control), "\u001b[1;5D")]
    [InlineData("Right", (int)(TerminalModifiers.Control | TerminalModifiers.Shift), "\u001b[1;6C")]
    [InlineData("Home", (int)(TerminalModifiers.Control | TerminalModifiers.Alternate), "\u001b[1;7H")]
    [InlineData("End", (int)(TerminalModifiers.Super), "\u001b[1;9F")]
    [InlineData("Delete", (int)(TerminalModifiers.Control), "\u001b[3;5~")]
    [InlineData("PageDown", (int)(TerminalModifiers.Shift), "\u001b[6;2~")]
    [InlineData("Insert", (int)(TerminalModifiers.Alternate), "\u001b[2;3~")]
    [InlineData("F1", (int)(TerminalModifiers.Shift), "\u001b[1;2P")]
    [InlineData("F4", (int)(TerminalModifiers.Control), "\u001b[1;5S")]
    [InlineData("F5", (int)(TerminalModifiers.Control), "\u001b[15;5~")]
    [InlineData("F12", (int)(TerminalModifiers.Alternate), "\u001b[24;3~")]
    public void ModifiedNavigationKeysCarryTheXtermModifierParameter(string key, int modifiers, string expected)
        => Assert.Equal(expected, Encode(key, (TerminalModifiers)modifiers, application: true));

    [Theory]
    [InlineData("F13", "\u001b[1;2P")]
    [InlineData("F16", "\u001b[1;2S")]
    [InlineData("F17", "\u001b[15;2~")]
    [InlineData("F24", "\u001b[24;2~")]
    public void FunctionKeysAboveTwelveAreShiftedFunctionKeys(string key, string expected)
        => Assert.Equal(expected, Encode(key));

    [Fact]
    public void ShiftTabIsBackTab()
    {
        Assert.Equal("\u001b[Z", Encode("Tab", TerminalModifiers.Shift));
        Assert.Equal("\u001b\t", Encode("Tab", TerminalModifiers.Alternate));
    }

    [Fact]
    public void BackspaceAndEscapeHonorControlAndAlternate()
    {
        Assert.Equal("\b", Encode("Backspace", TerminalModifiers.Control));
        Assert.Equal("\u001b\u007f", Encode("Backspace", TerminalModifiers.Alternate));
        Assert.Equal("\u001b\u001b", Encode("Escape", TerminalModifiers.Alternate));
        Assert.Equal("\u001b\r", Encode("Enter", TerminalModifiers.Alternate));
    }

    [Theory]
    [InlineData("A", 1)]
    [InlineData("C", 3)]
    [InlineData("D", 4)]
    [InlineData("L", 12)]
    [InlineData("Z", 26)]
    public void ControlLettersGiveControlCodes(string key, int code)
    {
        Assert.Equal(((char)code).ToString(), Encode(key, TerminalModifiers.Control));
        Assert.Equal(((char)code).ToString(), Encode(key, TerminalModifiers.Control | TerminalModifiers.Shift));
        Assert.Equal(((char)code).ToString(), Encode(key, TerminalModifiers.Control, "ignored"));
    }

    [Theory]
    [InlineData("Space", 0)]
    [InlineData("BracketLeft", 27)]
    [InlineData("Backslash", 28)]
    [InlineData("BracketRight", 29)]
    [InlineData("Digit6", 30)]
    [InlineData("Minus", 31)]
    [InlineData("Digit8", 127)]
    public void ControlPunctuationGivesTheClassicCodes(string key, int code)
        => Assert.Equal(((char)code).ToString(), Encode(key, TerminalModifiers.Control));

    [Fact]
    public void AlternateAddsAnEscapePrefix()
    {
        Assert.Equal("\u001bb", Encode("B", TerminalModifiers.Alternate));
        Assert.Equal("\u001bB", Encode("B", TerminalModifiers.Alternate | TerminalModifiers.Shift));
        Assert.Equal("\u001bx", Encode("X", TerminalModifiers.Alternate, "x"));
        Assert.Equal("\u001b\u0003", Encode("C", TerminalModifiers.Alternate | TerminalModifiers.Control));
        Assert.Equal("\u001b ", Encode("Space", TerminalModifiers.Alternate));
    }

    [Theory]
    [InlineData("A", false, "a")]
    [InlineData("A", true, "A")]
    [InlineData("Digit1", false, "1")]
    [InlineData("Digit1", true, "!")]
    [InlineData("Digit0", true, ")")]
    [InlineData("Comma", false, ",")]
    [InlineData("Comma", true, "<")]
    [InlineData("Minus", true, "_")]
    [InlineData("Equals", true, "+")]
    [InlineData("Semicolon", true, ":")]
    [InlineData("Quote", true, "\"")]
    [InlineData("Backquote", true, "~")]
    [InlineData("BracketLeft", true, "{")]
    [InlineData("Slash", true, "?")]
    public void PrintableKeysWithoutTextDeriveTheCharacter(string key, bool shift, string expected)
        => Assert.Equal(expected, Encode(key, shift ? TerminalModifiers.Shift : TerminalModifiers.None));

    [Fact]
    public void ProvidedTextWinsOverTheKeyCharacter()
    {
        Assert.Equal("é", Encode("E", TerminalModifiers.None, "é"));
        Assert.Equal("€", Encode(null, TerminalModifiers.None, "€"));
        Assert.Equal("\u001bé", Encode(null, TerminalModifiers.Alternate, "é"));
    }

    [Fact]
    public void KeysWithoutAnEncodingProduceNothing()
    {
        Assert.True(encoder.Encode("Unknown", TerminalModifiers.None, null, false).IsEmpty);
        Assert.True(encoder.Encode(null, TerminalModifiers.None, null, false).IsEmpty);
        Assert.True(encoder.Encode(null, TerminalModifiers.None, string.Empty, false).IsEmpty);
        Assert.True(encoder.Encode("F25", TerminalModifiers.None, null, false).IsEmpty);
    }
}
