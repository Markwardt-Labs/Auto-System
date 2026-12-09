namespace Markwardt.ControlScript;

/// <summary>
/// Holds the active theme of an instance and re-resolves every attached scene when it changes (<c>UserInterface.SetTheme</c>).
/// </summary>
internal interface IThemeManager
{
    /// <summary>
    /// Occurs after the active theme changed and every attached tree was resolved again.
    /// </summary>
    event Action<SceneTheme>? Changed;

    /// <summary>
    /// Gets the active theme, the dark theme until another is set.
    /// </summary>
    SceneTheme Active { get; }

    /// <summary>
    /// Gets the roots that are re-resolved when the theme changes.
    /// </summary>
    IReadOnlyCollection<SceneNode> Roots { get; }

    /// <summary>
    /// Registers a scene root and resolves it with the active theme.
    /// </summary>
    /// <param name="root">The window root.</param>
    /// <param name="styles">The top-level styles that apply to it, or null.</param>
    void Attach(SceneNode root, SceneStyleSheet? styles = null);

    /// <summary>
    /// Stops tracking a scene root.
    /// </summary>
    /// <param name="root">The window root.</param>
    /// <returns>True when it was attached.</returns>
    bool Detach(SceneNode root);

    /// <summary>
    /// Makes a theme active: loads the font files of the theme and of the themes it extends, then resolves every attached tree again, which also marks it for layout.
    /// </summary>
    /// <param name="theme">The theme.</param>
    /// <returns>The font files that could not be loaded.</returns>
    IReadOnlyList<string> SetTheme(SceneTheme theme);

    /// <summary>
    /// Resolves every attached tree again with the active theme, after the scene or the styles changed.
    /// </summary>
    void Refresh();
}

/// <inheritdoc />
internal sealed class ThemeManager(IStyleResolver resolver, IFontCatalog fonts, IThemeCatalog themes) : IThemeManager
{
    private readonly Dictionary<SceneNode, SceneStyleSheet?> attached = [];

    /// <inheritdoc />
    public event Action<SceneTheme>? Changed;

    /// <inheritdoc />
    public SceneTheme Active { get; private set; } = themes.Dark;

    /// <inheritdoc />
    public IReadOnlyCollection<SceneNode> Roots => attached.Keys;

    /// <inheritdoc />
    public void Attach(SceneNode root, SceneStyleSheet? styles = null)
    {
        attached[root] = styles;
        Resolve(root, styles);
    }

    /// <inheritdoc />
    public bool Detach(SceneNode root)
        => attached.Remove(root);

    /// <inheritdoc />
    public IReadOnlyList<string> SetTheme(SceneTheme theme)
    {
        List<string> failed = [.. theme.EffectiveFonts.Where(path => fonts.Load(path) is null)];
        Active = theme;
        Refresh();
        Changed?.Invoke(theme);
        return failed;
    }

    /// <inheritdoc />
    public void Refresh()
    {
        foreach (KeyValuePair<SceneNode, SceneStyleSheet?> entry in attached)
        {
            Resolve(entry.Key, entry.Value);
        }
    }

    private void Resolve(SceneNode root, SceneStyleSheet? styles)
    {
        resolver.Resolve(root, Active, styles);
        root.Invalidate();
    }
}
