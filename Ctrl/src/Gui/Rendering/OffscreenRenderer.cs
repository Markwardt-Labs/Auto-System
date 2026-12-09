namespace Markwardt.ControlScript;

/// <summary>
/// Renders a scene to pixels on a CPU raster surface, with no display or window needed: resolves styles, lays the tree out for the logical size and paints it.
/// </summary>
internal interface IOffscreenRenderer
{
    /// <summary>
    /// Renders a scene to a bitmap.
    /// </summary>
    /// <param name="root">The scene root, normally a window node.</param>
    /// <param name="width">The logical width of the window.</param>
    /// <param name="height">The logical height of the window.</param>
    /// <param name="scale">The display scale; the bitmap is <c>width * scale</c> by <c>height * scale</c> pixels.</param>
    /// <param name="theme">The theme, or null for the built-in dark theme.</param>
    /// <param name="timeMilliseconds">The animation clock for spinners and indeterminate progress.</param>
    /// <returns>The bitmap, which the caller disposes.</returns>
    SKBitmap RenderBitmap(SceneNode root, int width, int height, double scale = 1, SceneTheme? theme = null, double timeMilliseconds = 0);

    /// <summary>
    /// Renders a scene with options, including the window effects of an undecorated transparent window.
    /// </summary>
    /// <param name="root">The root, normally a window.</param>
    /// <param name="width">The layout width of the content.</param>
    /// <param name="height">The layout height of the content.</param>
    /// <param name="options">The options.</param>
    /// <returns>The bitmap, larger than the content by the shadow extent when window effects apply, and the content insets.</returns>
    OffscreenResult Render(SceneNode root, int width, int height, OffscreenOptions options);

    /// <summary>
    /// Renders a scene to PNG bytes.
    /// </summary>
    /// <param name="root">The scene root, normally a window node.</param>
    /// <param name="width">The logical width of the window.</param>
    /// <param name="height">The logical height of the window.</param>
    /// <param name="scale">The display scale.</param>
    /// <param name="theme">The theme, or null for the built-in dark theme.</param>
    /// <param name="timeMilliseconds">The animation clock for spinners and indeterminate progress.</param>
    /// <returns>The encoded PNG image.</returns>
    ReadOnlyMemory<byte> RenderPng(SceneNode root, int width, int height, double scale = 1, SceneTheme? theme = null, double timeMilliseconds = 0);
}

/// <inheritdoc />
internal sealed class OffscreenRenderer(IStyleResolver resolver, ILayoutEngine layout, ISceneRenderer renderer, IThemeCatalog themes) : IOffscreenRenderer
{
    /// <inheritdoc />
    public SKBitmap RenderBitmap(SceneNode root, int width, int height, double scale = 1, SceneTheme? theme = null, double timeMilliseconds = 0)
        => Render(root, width, height, new OffscreenOptions { Scale = scale, Theme = theme, TimeMilliseconds = timeMilliseconds }).Bitmap;

    /// <inheritdoc />
    public OffscreenResult Render(SceneNode root, int width, int height, OffscreenOptions options)
    {
        SceneTheme active = options.Theme ?? themes.Dark;
        resolver.Resolve(root, active, options.Styles);
        bool effects = options.WindowEffects == true && root.Kind == SceneWidgetKind.Window && !root.Properties.Get("Decorated", true) && root.Properties.Get("Transparent", false);
        if (root.Kind == SceneWidgetKind.Window && options.WindowEffects is not null && !effects)
        {
            root.Computed = Flatten(root.Computed, active);
        }

        layout.Layout(root, width, height);
        SceneInsets extent = effects ? ShadowExtent(root.Computed.Shadows) : default;
        int pixelWidth = Math.Max(1, (int)Math.Round((width + extent.Horizontal) * options.Scale));
        int pixelHeight = Math.Max(1, (int)Math.Round((height + extent.Vertical) * options.Scale));
        SKBitmap bitmap = new(new SKImageInfo(pixelWidth, pixelHeight, SKColorType.Rgba8888, SKAlphaType.Premul));
        using SKCanvas canvas = new(bitmap);
        canvas.Clear(SKColors.Transparent);
        canvas.Scale((float)options.Scale);
        canvas.Translate((float)extent.Left, (float)extent.Top);
        renderer.Render(root, canvas, active, options.TimeMilliseconds);
        return new OffscreenResult(bitmap, extent);
    }

    /// <inheritdoc />
    public ReadOnlyMemory<byte> RenderPng(SceneNode root, int width, int height, double scale = 1, SceneTheme? theme = null, double timeMilliseconds = 0)
    {
        using SKBitmap bitmap = RenderBitmap(root, width, height, scale, theme, timeMilliseconds);
        using SKData data = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }

    private ComputedStyle Flatten(ComputedStyle style, SceneTheme theme)
    {
        SceneColor background = style.BackgroundColor ?? SceneColor.Transparent;
        SceneColor opaque = background.A == 255 ? background : theme.Color("Background").Mix(background with { A = 255 }, background.A / 255.0) with { A = 255 };
        return style with { CornerRadius = default, Shadows = [], Opacity = 1, BackgroundColor = style.BackgroundGradient is null ? opaque : null };
    }

    private SceneInsets ShadowExtent(IReadOnlyList<SceneShadow> shadows)
    {
        double top = 0;
        double right = 0;
        double bottom = 0;
        double left = 0;
        foreach (SceneShadow shadow in shadows)
        {
            double reach = Math.Max(0, shadow.Blur + shadow.Spread);
            left = Math.Max(left, reach - shadow.X);
            right = Math.Max(right, reach + shadow.X);
            top = Math.Max(top, reach - shadow.Y);
            bottom = Math.Max(bottom, reach + shadow.Y);
        }

        return new SceneInsets(Math.Ceiling(top), Math.Ceiling(right), Math.Ceiling(bottom), Math.Ceiling(left));
    }
}
