namespace Markwardt.ControlScript.Tests;

public sealed class DesktopEntryParserTests
{
    private readonly DesktopEntryParser parser = new();

    private DesktopEntry? Parse(string text, params string[] locales)
        => parser.Parse("app.desktop", "/usr/share/applications/app.desktop", text, locales);

    private readonly string basic = """
        [Desktop Entry]
        Type=Application
        Name=Text Editor
        Name[de]=Texteditor
        Name[de_AT]=Texteditor Österreich
        Comment=Edit text
        Comment[de]=Text bearbeiten
        Icon=text-editor
        Exec=gedit %U
        TryExec=gedit
        Path=/home/u
        StartupWMClass=Gedit
        Terminal=false
        NoDisplay=false
        OnlyShowIn=GNOME;Unity;
        NotShowIn=KDE;

        [Desktop Action New]
        Name=New Window
        Exec=gedit --new-window
        """;

    [Fact]
    public void ABasicEntryIsParsed()
    {
        DesktopEntry entry = Parse(basic)!;
        Assert.Equal("app.desktop", entry.Id);
        Assert.Equal("/usr/share/applications/app.desktop", entry.FilePath);
        Assert.Equal("Text Editor", entry.Name);
        Assert.Equal("Edit text", entry.Comment);
        Assert.Equal("text-editor", entry.Icon);
        Assert.Equal("gedit %U", entry.Exec);
        Assert.Equal("gedit", entry.TryExec);
        Assert.Equal("/home/u", entry.WorkingDirectory);
        Assert.Equal("Gedit", entry.StartupWindowClass);
        Assert.False(entry.Terminal);
        Assert.False(entry.NoDisplay);
        Assert.Equal(["GNOME", "Unity"], entry.OnlyShowIn);
        Assert.Equal(["KDE"], entry.NotShowIn);
    }

    [Fact]
    public void OnlyTheDesktopEntryGroupIsRead()
        => Assert.Equal("Text Editor", Parse(basic)!.Name);

    [Theory]
    [InlineData("de_AT", "Texteditor Österreich")]
    [InlineData("de", "Texteditor")]
    [InlineData("fr", "Text Editor")]
    public void NamesAreLocalized(string locale, string expected)
        => Assert.Equal(expected, Parse(basic, locale)!.Name);

    [Fact]
    public void LocalesAreTriedInOrder()
        => Assert.Equal("Texteditor Österreich", Parse(basic, "de_AT", "de")!.Name);

    [Fact]
    public void CommentsAreLocalizedToo()
        => Assert.Equal("Text bearbeiten", Parse(basic, "de")!.Comment);

    [Theory]
    [InlineData("Type=Link")]
    [InlineData("Type=Directory")]
    [InlineData("")]
    public void OnlyApplicationsAreEntries(string type)
        => Assert.Null(Parse($"[Desktop Entry]\n{type}\nName=X\nExec=x"));

    [Fact]
    public void AnEntryWithoutANameIsRejected()
        => Assert.Null(Parse("[Desktop Entry]\nType=Application\nExec=x"));

    [Fact]
    public void KeysOutsideTheDesktopEntryGroupAreIgnored()
        => Assert.Null(Parse("Type=Application\nName=X\n[Other]\nType=Application\nName=Y"));

    [Fact]
    public void CommentsAndBlankLinesAreSkipped()
        => Assert.Equal("X", Parse("# comment\n\n[Desktop Entry]\n# another\nType=Application\n\nName=X")!.Name);

    [Fact]
    public void TheFirstOccurrenceOfAKeyWins()
        => Assert.Equal("First", Parse("[Desktop Entry]\nType=Application\nName=First\nName=Second")!.Name);

    [Theory]
    [InlineData("Terminal=true", true)]
    [InlineData("Terminal=false", false)]
    [InlineData("Terminal=1", false)]
    public void BooleansAreStrict(string line, bool expected)
        => Assert.Equal(expected, Parse($"[Desktop Entry]\nType=Application\nName=X\n{line}")!.Terminal);

    [Fact]
    public void NoDisplayHiddenAndDBusActivatableAreRead()
    {
        DesktopEntry entry = Parse("[Desktop Entry]\nType=Application\nName=X\nNoDisplay=true\nHidden=true\nDBusActivatable=true")!;
        Assert.True(entry.NoDisplay);
        Assert.True(entry.Hidden);
        Assert.True(entry.DbusActivatable);
    }

    [Theory]
    [InlineData("A\\sB", "A B")]
    [InlineData("A\\nB", "A\nB")]
    [InlineData("A\\tB", "A\tB")]
    [InlineData("A\\\\B", "A\\B")]
    [InlineData("A\\;B", "A;B")]
    public void ValueEscapesAreResolved(string raw, string expected)
        => Assert.Equal(expected, Parse($"[Desktop Entry]\nType=Application\nName={raw}")!.Name);

    [Fact]
    public void ListEscapesKeepSemicolons()
        => Assert.Equal(["A;B", "C"], Parse("[Desktop Entry]\nType=Application\nName=X\nOnlyShowIn=A\\;B;C;")!.OnlyShowIn);

    [Fact]
    public void WindowsLineEndingsAreAccepted()
        => Assert.Equal("X", Parse("[Desktop Entry]\r\nType=Application\r\nName=X\r\n")!.Name);

    [Fact]
    public void MissingOptionalKeysAreEmpty()
    {
        DesktopEntry entry = Parse("[Desktop Entry]\nType=Application\nName=X")!;
        Assert.Equal(string.Empty, entry.Icon);
        Assert.Equal(string.Empty, entry.Exec);
        Assert.Equal(string.Empty, entry.Comment);
        Assert.Empty(entry.OnlyShowIn);
    }

    [Fact]
    public void SpacesAroundTheEqualsSignAreTolerated()
        => Assert.Equal("X", Parse("[Desktop Entry]\nType = Application\nName = X")!.Name);
}
