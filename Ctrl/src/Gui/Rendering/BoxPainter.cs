namespace Markwardt.ControlScript;

/// <summary>
/// Paints the box of a node: shadows, background (color or gradient), and border, honoring corner radii.
/// </summary>
internal interface IBoxPainter
{
    /// <summary>
    /// Paints the box.
    /// </summary>
    /// <param name="canvas">The canvas, translated to the node's origin.</param>
    /// <param name="style">The computed style.</param>
    /// <param name="box">The border box in the canvas coordinates.</param>
    void Paint(SKCanvas canvas, ComputedStyle style, SceneRect box);

    /// <summary>
    /// Paints the box of a part of a control: like <see cref="Paint" />, and the part's own opacity applies to it.
    /// </summary>
    /// <param name="canvas">The canvas.</param>
    /// <param name="style">The computed style of the part.</param>
    /// <param name="box">The rectangle of the part.</param>
    void PaintPart(SKCanvas canvas, ComputedStyle style, SceneRect box);

    /// <summary>
    /// Clips the canvas to the padding box (inside the border) with rounded corners.
    /// </summary>
    /// <param name="canvas">The canvas.</param>
    /// <param name="style">The computed style.</param>
    /// <param name="box">The border box.</param>
    void ClipToPaddingBox(SKCanvas canvas, ComputedStyle style, SceneRect box);
}

/// <inheritdoc />
internal sealed class BoxPainter : IBoxPainter
{
    /// <inheritdoc />
    public void Paint(SKCanvas canvas, ComputedStyle style, SceneRect box)
    {
        SKRect rect = box.ToSkia();
        SKRoundRect outer = style.CornerRadius.ToRoundRect(rect);
        foreach (SceneShadow shadow in style.Shadows)
        {
            using SKPaint paint = new()
            {
                IsAntialias = true,
                Color = SKColors.Black,
                ImageFilter = SKImageFilter.CreateDropShadowOnly((float)shadow.X, (float)shadow.Y, (float)(shadow.Blur / 2), (float)(shadow.Blur / 2), shadow.Color.ToSkia()),
            };
            SKRect grown = SKRect.Inflate(rect, (float)shadow.Spread, (float)shadow.Spread);
            canvas.DrawRoundRect(style.CornerRadius.ToRoundRect(grown, -shadow.Spread), paint);
        }

        if (style.BackgroundGradient is not null)
        {
            using SKPaint paint = new() { IsAntialias = true, Shader = CreateGradient(style.BackgroundGradient, rect) };
            canvas.DrawRoundRect(outer, paint);
        }
        else if (style.BackgroundColor is { IsTransparent: false } color)
        {
            using SKPaint paint = new() { IsAntialias = true, Color = color.ToSkia() };
            canvas.DrawRoundRect(outer, paint);
        }

        if (style.BorderWidth > 0 && !style.BorderColor.IsTransparent)
        {
            float half = (float)(style.BorderWidth / 2);
            SKRect inset = new(rect.Left + half, rect.Top + half, rect.Right - half, rect.Bottom - half);
            using SKPaint paint = new() { IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = (float)style.BorderWidth, Color = style.BorderColor.ToSkia() };
            canvas.DrawRoundRect(style.CornerRadius.ToRoundRect(inset, style.BorderWidth / 2), paint);
        }
    }

    /// <inheritdoc />
    public void PaintPart(SKCanvas canvas, ComputedStyle style, SceneRect box)
    {
        if (style.Opacity >= 1)
        {
            Paint(canvas, style, box);
            return;
        }

        using SKPaint layer = new() { Color = new SKColor(255, 255, 255, (byte)Math.Round(style.Opacity * 255)) };
        int saved = canvas.SaveLayer(layer);
        Paint(canvas, style, box);
        canvas.RestoreToCount(saved);
    }

    /// <inheritdoc />
    public void ClipToPaddingBox(SKCanvas canvas, ComputedStyle style, SceneRect box)
    {
        double border = style.BorderWidth;
        SceneRect padding = new(box.X + border, box.Y + border, Math.Max(0, box.Width - (2 * border)), Math.Max(0, box.Height - (2 * border)));
        canvas.ClipRoundRect(style.CornerRadius.ToRoundRect(padding.ToSkia(), border), SKClipOperation.Intersect, true);
    }

    private SKShader CreateGradient(SceneGradient gradient, SKRect rect)
    {
        double angle = gradient.Angle * Math.PI / 180;
        double dx = Math.Sin(angle);
        double dy = -Math.Cos(angle);
        double length = (Math.Abs(rect.Width * dx)) + (Math.Abs(rect.Height * dy));
        SKPoint center = new(rect.MidX, rect.MidY);
        SKPoint start = new((float)(center.X - (dx * length / 2)), (float)(center.Y - (dy * length / 2)));
        SKPoint end = new((float)(center.X + (dx * length / 2)), (float)(center.Y + (dy * length / 2)));
        SKColor[] colors = [.. gradient.Stops.Select(stop => stop.Color.ToSkia())];
        float[] positions = [.. gradient.Stops.Select(stop => (float)Math.Clamp(stop.Position, 0, 1))];
        return SKShader.CreateLinearGradient(start, end, colors, positions, SKShaderTileMode.Clamp);
    }
}
