namespace Markwardt.ControlScript.Tests;

public sealed class FontCatalogTests
{
    private readonly GuiServices services = new();

    private readonly SceneBuilder b = new();

    private string? FindFontFile()
    {
        System.Diagnostics.ProcessStartInfo info = new("fc-list", ": file family") { RedirectStandardOutput = true, UseShellExecute = false };
        using System.Diagnostics.Process? process = System.Diagnostics.Process.Start(info);
        string output = process!.StandardOutput.ReadToEnd();
        process.WaitForExit();
        return output
            .Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(line => line.Split(':')[0].Trim())
            .FirstOrDefault(path => path.EndsWith("DejaVuSans.ttf", StringComparison.Ordinal) && File.Exists(path))
            ?? output.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(line => line.Split(':')[0].Trim()).FirstOrDefault(path => path.EndsWith(".ttf", StringComparison.Ordinal) && File.Exists(path));
    }

    [Fact]
    public void LoadingAFontFileRegistersItsFamilyName()
    {
        string path = FindFontFile()!;
        FontCatalog catalog = new();

        string? family = catalog.Load(path);

        Assert.False(string.IsNullOrEmpty(family));
        Assert.Contains(family, catalog.Families);
        Assert.Equal(1, catalog.Version);
        Assert.NotNull(catalog.Find(family!.ToUpperInvariant(), 400, false));
        Assert.Equal(family, catalog.Load(path));
        Assert.Equal(1, catalog.Version);
    }

    [Fact]
    public void MissingOrInvalidFilesAreRejected()
    {
        FontCatalog catalog = new();
        string notAFont = Path.GetTempFileName();
        File.WriteAllText(notAFont, "not a font");

        Assert.Null(catalog.Load("/nonexistent/font.ttf"));
        Assert.Null(catalog.Load(notAFont));
        Assert.Equal(0, catalog.Version);
        Assert.Null(catalog.Find("Nothing", 400, false));
        File.Delete(notAFont);
    }

    [Fact]
    public void ProviderUsesAThemeFontOnceItsFamilyIsRegistered()
    {
        string path = FindFontFile()!;
        FontCatalog catalog = new();
        FontProvider provider = new(catalog);
        SceneTextStyle style = new() { Families = ["Zzz Registered Family"], Size = 14, LineHeight = 1.25 };
        string fallbackFamily = provider.GetTypeface(style).FamilyName;
        string family = catalog.Load(path)!;

        SKTypeface fromFile = provider.GetTypeface(style with { Families = [family] });

        Assert.Equal(family, fromFile.FamilyName);
        Assert.NotEmpty(fallbackFamily);
    }

    [Fact]
    public void ThemeFontsAreLoadedBySettingTheThemeAndUsedByTheFontToken()
    {
        string path = FindFontFile()!;
        SceneNode text = b.Text("Hello");
        SceneNode window = b.Window(text);
        services.ThemeManager.Attach(window);
        SceneTheme theme = services.Themes.Dark.Extend("Branded", new Dictionary<string, object> { ["Font"] = "DejaVu Sans" }, fonts: [path]);

        IReadOnlyList<string> failed = services.ThemeManager.SetTheme(theme);

        Assert.Empty(failed);
        Assert.Contains("DejaVu Sans", services.FontCatalog.Families);
        Assert.Equal(["DejaVu Sans"], text.Computed.Font.ToArray());
        Assert.Equal("DejaVu Sans", services.Fonts.GetTypeface(text.Computed.TextStyle).FamilyName);
    }

    [Fact]
    public void MissingThemeFontIsReportedAndNothingFails()
    {
        SceneTheme theme = services.Themes.Dark.Extend("Broken", new Dictionary<string, object>(), fonts: ["~/does/not/exist.ttf"]);

        IReadOnlyList<string> failed = services.ThemeManager.SetTheme(theme);

        Assert.Equal(["~/does/not/exist.ttf"], failed.ToArray());
        Assert.Same(theme, services.ThemeManager.Active);
    }
}
