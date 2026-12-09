namespace Markwardt.ControlScript;

/// <summary>
/// Resolves font settings to Skia typefaces through the system font configuration and splits text into runs, falling back to other fonts for missing glyphs.
/// </summary>
internal interface IFontProvider
{
    /// <summary>
    /// Finds the typeface for the style's first available family, weight and slant.
    /// </summary>
    /// <param name="style">The font settings.</param>
    /// <returns>The typeface.</returns>
    SKTypeface GetTypeface(SceneTextStyle style);

    /// <summary>
    /// Creates a font of the style's size for a typeface.
    /// </summary>
    /// <param name="style">The font settings.</param>
    /// <param name="typeface">The typeface.</param>
    /// <returns>The font, which is shared and must not be disposed or modified.</returns>
    SKFont GetFont(SceneTextStyle style, SKTypeface typeface);

    /// <summary>
    /// Splits one line of text into runs by font and measures them.
    /// </summary>
    /// <param name="text">The text without line breaks.</param>
    /// <param name="style">The font settings.</param>
    /// <returns>The runs in order.</returns>
    IReadOnlyList<FontRun> Split(string text, SceneTextStyle style);
}

/// <inheritdoc />
internal sealed class FontProvider(IFontCatalog? catalog = null) : IFontProvider
{
    private readonly Lock gate = new();

    private readonly IFontCatalog fontCatalog = catalog ?? new FontCatalog();

    private int catalogVersion;

    private readonly Dictionary<string, SKTypeface> typefaces = [];

    private readonly Dictionary<(SKTypeface, double), SKFont> fonts = [];

    private readonly Dictionary<(int, int, bool), SKTypeface?> fallbacks = [];

    private readonly HashSet<string> families = new(SKFontManager.Default.GetFontFamilies(), StringComparer.OrdinalIgnoreCase);

    private readonly HashSet<string> generics = new(["sans-serif", "serif", "monospace", "sans", "system-ui", "cursive", "fantasy"], StringComparer.OrdinalIgnoreCase);

    /// <inheritdoc />
    public SKTypeface GetTypeface(SceneTextStyle style)
    {
        string key = string.Join('|', style.Families) + "|" + style.Weight + "|" + style.Italic;
        lock (gate)
        {
            if (catalogVersion != fontCatalog.Version)
            {
                typefaces.Clear();
                fonts.Clear();
                catalogVersion = fontCatalog.Version;
            }

            if (typefaces.TryGetValue(key, out SKTypeface? cached))
            {
                return cached;
            }

            SKFontStyle fontStyle = new(style.Weight, (int)SKFontStyleWidth.Normal, style.Italic ? SKFontStyleSlant.Italic : SKFontStyleSlant.Upright);
            SKTypeface? found = null;
            foreach (string family in style.Families)
            {
                found = fontCatalog.Find(family, style.Weight, style.Italic);
                if (found is not null)
                {
                    break;
                }

                if (families.Contains(family) || generics.Contains(family))
                {
                    found = SKFontManager.Default.MatchFamily(family, fontStyle);
                    if (found is not null)
                    {
                        break;
                    }
                }
            }

            found ??= SKFontManager.Default.MatchFamily("sans-serif", fontStyle) ?? SKTypeface.Default;
            typefaces[key] = found;
            return found;
        }
    }

    /// <inheritdoc />
    public SKFont GetFont(SceneTextStyle style, SKTypeface typeface)
    {
        lock (gate)
        {
            if (!fonts.TryGetValue((typeface, style.Size), out SKFont? font))
            {
                font = new SKFont(typeface, (float)style.Size) { Subpixel = true, Edging = SKFontEdging.SubpixelAntialias, Hinting = SKFontHinting.None };
                fonts[(typeface, style.Size)] = font;
            }

            return font;
        }
    }

    /// <inheritdoc />
    public IReadOnlyList<FontRun> Split(string text, SceneTextStyle style)
    {
        if (text.Length == 0)
        {
            return [];
        }

        SKTypeface primary = GetTypeface(style);
        List<FontRun> runs = [];
        System.Text.StringBuilder current = new();
        SKTypeface currentFace = primary;
        foreach (System.Text.Rune rune in text.EnumerateRunes())
        {
            SKTypeface face = primary;
            if (!char.IsWhiteSpace((char)Math.Min(rune.Value, 0xFFFF)) && primary.GetGlyphs(rune.ToString()).FirstOrDefault() == 0)
            {
                face = Fallback(rune.Value, style) ?? primary;
            }

            if (face != currentFace && current.Length > 0)
            {
                runs.Add(MakeRun(current.ToString(), currentFace, style));
                current.Clear();
            }

            currentFace = face;
            current.Append(rune.ToString());
        }

        if (current.Length > 0)
        {
            runs.Add(MakeRun(current.ToString(), currentFace, style));
        }

        return runs;
    }

    private FontRun MakeRun(string text, SKTypeface face, SceneTextStyle style)
    {
        SKFont font = GetFont(style, face);
        double width = font.MeasureText(text) + (style.LetterSpacing * new System.Globalization.StringInfo(text).LengthInTextElements);
        return new FontRun(text, font, width);
    }

    private SKTypeface? Fallback(int codepoint, SceneTextStyle style)
    {
        lock (gate)
        {
            (int, int, bool) key = (codepoint, style.Weight, style.Italic);
            if (!fallbacks.TryGetValue(key, out SKTypeface? face))
            {
                SKFontStyle fontStyle = new(style.Weight, (int)SKFontStyleWidth.Normal, style.Italic ? SKFontStyleSlant.Italic : SKFontStyleSlant.Upright);
                face = SKFontManager.Default.MatchCharacter(style.Families.FirstOrDefault(), fontStyle, null, codepoint);
                fallbacks[key] = face;
            }

            return face;
        }
    }
}
