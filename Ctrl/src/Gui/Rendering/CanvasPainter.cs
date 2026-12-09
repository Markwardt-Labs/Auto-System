namespace Markwardt.ControlScript;

/// <summary>
/// Replays the recorded commands of a canvas node on a Skia canvas.
/// </summary>
internal interface ICanvasPainter
{
    /// <summary>
    /// Draws the commands.
    /// </summary>
    /// <param name="canvas">The canvas, translated to the origin of the drawing area and clipped to it.</param>
    /// <param name="commands">The commands in order.</param>
    void Draw(SKCanvas canvas, IReadOnlyList<CanvasCommand> commands);
}

/// <inheritdoc />
internal sealed class CanvasPainter(IFontProvider fonts, ITextMeasurer measurer, IImageProvider images) : ICanvasPainter
{
    /// <inheritdoc />
    public void Draw(SKCanvas canvas, IReadOnlyList<CanvasCommand> commands)
    {
        int depth = 0;
        int baseCount = canvas.SaveCount;
        foreach (CanvasCommand command in commands)
        {
            switch (command.Kind)
            {
                case CanvasCommandKind.Save:
                    canvas.Save();
                    depth++;
                    break;
                case CanvasCommandKind.Restore:
                    if (depth > 0)
                    {
                        canvas.Restore();
                        depth--;
                    }

                    break;
                case CanvasCommandKind.Translate:
                    canvas.Translate((float)command.X, (float)command.Y);
                    break;
                case CanvasCommandKind.Scale:
                    canvas.Scale((float)command.Width, (float)command.Height);
                    break;
                case CanvasCommandKind.Clip:
                    canvas.ClipRect(new SKRect((float)command.X, (float)command.Y, (float)(command.X + command.Width), (float)(command.Y + command.Height)), SKClipOperation.Intersect, true);
                    break;
                default:
                    DrawShape(canvas, command);
                    break;
            }
        }

        canvas.RestoreToCount(baseCount);
    }

    private void DrawShape(SKCanvas canvas, CanvasCommand command)
    {
        bool stroke = command.Kind is CanvasCommandKind.StrokeRectangle or CanvasCommandKind.StrokeCircle or CanvasCommandKind.DrawLine or CanvasCommandKind.DrawPolyline;
        using SKPaint paint = new()
        {
            IsAntialias = true,
            Color = command.Color.ToSkia(),
            Style = stroke ? SKPaintStyle.Stroke : SKPaintStyle.Fill,
            StrokeWidth = (float)command.LineWidth,
            StrokeJoin = SKStrokeJoin.Round,
            StrokeCap = SKStrokeCap.Round,
        };
        SKRect rect = new((float)command.X, (float)command.Y, (float)(command.X + command.Width), (float)(command.Y + command.Height));
        switch (command.Kind)
        {
            case CanvasCommandKind.FillRectangle or CanvasCommandKind.StrokeRectangle:
                canvas.DrawRect(rect, paint);
                break;
            case CanvasCommandKind.FillRoundedRectangle:
                canvas.DrawRoundRect(rect, (float)command.Radius, (float)command.Radius, paint);
                break;
            case CanvasCommandKind.FillCircle or CanvasCommandKind.StrokeCircle:
                canvas.DrawCircle((float)command.X, (float)command.Y, (float)command.Radius, paint);
                break;
            case CanvasCommandKind.DrawLine:
                canvas.DrawLine((float)command.X, (float)command.Y, (float)command.Width, (float)command.Height, paint);
                break;
            case CanvasCommandKind.DrawPolyline or CanvasCommandKind.FillPolygon:
                DrawPath(canvas, command, paint);
                break;
            case CanvasCommandKind.DrawText:
                DrawText(canvas, command, paint);
                break;
            case CanvasCommandKind.DrawImage:
                DrawImage(canvas, command, rect);
                break;
        }
    }

    private void DrawPath(SKCanvas canvas, CanvasCommand command, SKPaint paint)
    {
        if (command.Points.Count < 2)
        {
            return;
        }

        using SKPath path = new();
        path.MoveTo((float)command.Points[0].X, (float)command.Points[0].Y);
        foreach (ScenePoint point in command.Points.Skip(1))
        {
            path.LineTo((float)point.X, (float)point.Y);
        }

        if (command.Kind == CanvasCommandKind.FillPolygon)
        {
            path.Close();
        }

        canvas.DrawPath(path, paint);
    }

    private void DrawText(SKCanvas canvas, CanvasCommand command, SKPaint paint)
    {
        SceneTextStyle style = new() { Size = command.FontSize, Families = command.Families ?? ["sans-serif"], Weight = command.Bold ? 700 : 400, Italic = command.Italic };
        SceneFontMetrics metrics = measurer.GetMetrics(style);
        float baseline = (float)(command.Y + ((style.LineHeightPixels - metrics.Height) / 2) + metrics.Ascent);
        double x = command.X;
        foreach (FontRun run in fonts.Split(command.Text ?? string.Empty, style))
        {
            canvas.DrawText(run.Text, (float)x, baseline, run.Font, paint);
            x += run.Width;
        }
    }

    private void DrawImage(SKCanvas canvas, CanvasCommand command, SKRect rect)
    {
        SKImage? image = images.Load(command.Path ?? string.Empty);
        if (image is null)
        {
            return;
        }

        SKRect target = command.HasSize ? rect : new SKRect((float)command.X, (float)command.Y, (float)(command.X + image.Width), (float)(command.Y + image.Height));
        canvas.DrawImage(image, new SKRect(0, 0, image.Width, image.Height), target, new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
    }
}
