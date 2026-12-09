namespace Markwardt.ControlScript;

/// <summary>
/// Provides the built-in themes and derives new ones.
/// </summary>
internal interface IThemeCatalog
{
    /// <summary>
    /// Gets the built-in dark theme.
    /// </summary>
    SceneTheme Dark { get; }

    /// <summary>
    /// Gets the built-in light theme.
    /// </summary>
    SceneTheme Light { get; }

    /// <summary>
    /// Finds a built-in theme by name.
    /// </summary>
    /// <param name="name">The theme name (<c>Dark</c> or <c>Light</c>).</param>
    /// <returns>The theme, or null.</returns>
    SceneTheme? Find(string name);
}

/// <inheritdoc />
internal sealed class ThemeCatalog : IThemeCatalog
{
    /// <inheritdoc />
    public SceneTheme Dark { get; } = new()
    {
        Name = "Dark",
        Tokens = new Dictionary<string, object>
        {
            ["Background"] = SceneColor.Parse("#1b1d23"),
            ["Surface"] = SceneColor.Parse("#262932"),
            ["SurfaceAlternate"] = SceneColor.Parse("#30343f"),
            ["Text"] = SceneColor.Parse("#e6e8ee"),
            ["TextMuted"] = SceneColor.Parse("#9aa1b0"),
            ["Accent"] = SceneColor.Parse("#4f8cff"),
            ["AccentText"] = SceneColor.Parse("#ffffff"),
            ["Border"] = SceneColor.Parse("#3a3f4b"),
            ["Danger"] = SceneColor.Parse("#e5484d"),
            ["Warning"] = SceneColor.Parse("#f5a524"),
            ["Success"] = SceneColor.Parse("#30a46c"),
            ["CornerRadius"] = 6.0,
            ["Spacing"] = 8.0,
            ["FontSize"] = 14.0,
            ["Font"] = "sans-serif",
            ["MonospaceFont"] = "monospace",
        },
    };

    /// <inheritdoc />
    public SceneTheme Light { get; } = new()
    {
        Name = "Light",
        Tokens = new Dictionary<string, object>
        {
            ["Background"] = SceneColor.Parse("#f5f6f8"),
            ["Surface"] = SceneColor.Parse("#ffffff"),
            ["SurfaceAlternate"] = SceneColor.Parse("#eceef2"),
            ["Text"] = SceneColor.Parse("#1d2129"),
            ["TextMuted"] = SceneColor.Parse("#6b7280"),
            ["Accent"] = SceneColor.Parse("#2563eb"),
            ["AccentText"] = SceneColor.Parse("#ffffff"),
            ["Border"] = SceneColor.Parse("#d4d8e0"),
            ["Danger"] = SceneColor.Parse("#dc2626"),
            ["Warning"] = SceneColor.Parse("#d97706"),
            ["Success"] = SceneColor.Parse("#16a34a"),
            ["CornerRadius"] = 6.0,
            ["Spacing"] = 8.0,
            ["FontSize"] = 14.0,
            ["Font"] = "sans-serif",
            ["MonospaceFont"] = "monospace",
        },
    };

    /// <inheritdoc />
    public SceneTheme? Find(string name)
        => name switch
        {
            "Dark" => Dark,
            "Light" => Light,
            _ => null,
        };
}
