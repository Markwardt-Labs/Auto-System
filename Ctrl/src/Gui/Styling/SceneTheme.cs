namespace Markwardt.ControlScript;

/// <summary>
/// A set of design tokens, optionally extending another theme (`theme Ocean extends Dark`).
/// </summary>
internal sealed record SceneTheme
{
    /// <summary>
    /// Gets the theme name.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// Gets the theme this one extends, or null for a root theme.
    /// </summary>
    public SceneTheme? Parent { get; init; }

    /// <summary>
    /// Gets the tokens this theme sets itself (colors as <see cref="SceneColor" />, numbers as double, fonts as string).
    /// </summary>
    public IReadOnlyDictionary<string, object> Tokens { get; init; } = new Dictionary<string, object>();

    /// <summary>
    /// Gets the type styles this theme declares itself (<c>style for Button</c> in the theme body).
    /// </summary>
    public IReadOnlyList<SceneStyle> TypeStyles { get; init; } = [];

    /// <summary>
    /// Gets the font files this theme loads itself.
    /// </summary>
    public IReadOnlyList<string> Fonts { get; init; } = [];

    /// <summary>
    /// Gets the names of every token the theme or a theme it extends sets, including user-defined ones.
    /// </summary>
    public IReadOnlyCollection<string> TokenNames => [.. (Parent?.TokenNames ?? []).Concat(Tokens.Keys).Distinct()];

    /// <summary>
    /// Gets the type styles of the theme chain in cascade order: those of the extended themes first, then this theme's own, so later ones win.
    /// </summary>
    public IReadOnlyList<SceneStyle> EffectiveTypeStyles => [.. (Parent?.EffectiveTypeStyles ?? []), .. TypeStyles];

    /// <summary>
    /// Gets the font files of the theme chain, extended themes first.
    /// </summary>
    public IReadOnlyList<string> EffectiveFonts => [.. (Parent?.EffectiveFonts ?? []), .. Fonts];

    /// <summary>
    /// Creates a derived theme that overrides tokens.
    /// </summary>
    /// <param name="name">The new theme name.</param>
    /// <param name="overrides">The tokens to override or add; values may be colors, numbers, hexadecimal strings or font names.</param>
    /// <param name="typeStyles">The type styles the derived theme adds on top of the inherited ones, or null.</param>
    /// <param name="fonts">The font files the derived theme loads, or null.</param>
    /// <returns>The derived theme.</returns>
    public SceneTheme Extend(string name, IEnumerable<KeyValuePair<string, object>> overrides, IEnumerable<SceneStyle>? typeStyles = null, IEnumerable<string>? fonts = null)
        => new()
        {
            Name = name,
            Parent = this,
            Tokens = overrides.ToDictionary(entry => entry.Key, entry => ConvertToken(entry.Key, entry.Value)),
            TypeStyles = [.. typeStyles ?? []],
            Fonts = [.. fonts ?? []],
        };

    /// <summary>
    /// Reads a token, searching the theme and then the themes it extends.
    /// </summary>
    /// <param name="token">The token name.</param>
    /// <returns>The value, or null when no theme sets it.</returns>
    public object? Token(string token)
        => Tokens.TryGetValue(token, out object? value) ? value : Parent?.Token(token);

    /// <summary>
    /// Determines whether a theme of the chain sets a token.
    /// </summary>
    /// <param name="token">The token name.</param>
    /// <returns>True when the token exists.</returns>
    public bool HasToken(string token)
        => Token(token) is not null;

    /// <summary>
    /// Reads a color token.
    /// </summary>
    /// <param name="token">The token name.</param>
    /// <returns>The color, or magenta when the token is missing.</returns>
    public SceneColor Color(string token)
        => Token(token) is SceneColor color ? color : new SceneColor(255, 0, 255);

    /// <summary>
    /// Reads a numeric token.
    /// </summary>
    /// <param name="token">The token name.</param>
    /// <param name="fallback">The value when the token is missing.</param>
    /// <returns>The number.</returns>
    public double Number(string token, double fallback = 0)
        => Token(token) is double number ? number : fallback;

    /// <summary>
    /// Reads a font token.
    /// </summary>
    /// <param name="token">The token name.</param>
    /// <returns>The family name.</returns>
    public string Font(string token)
        => Token(token) as string ?? "sans-serif";

    private object ConvertToken(string token, object value)
        => token switch
        {
            "CornerRadius" or "Spacing" or "FontSize" => Convert.ToDouble(value, System.Globalization.CultureInfo.InvariantCulture),
            "Font" or "MonospaceFont" => value.ToString() ?? "sans-serif",
            _ => value is string text && text.StartsWith('#') ? SceneColor.Parse(text) : value,
        };
}
