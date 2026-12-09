namespace Markwardt.ControlScript;

/// <summary>
/// Paints a laid-out scene tree to a Skia canvas.
/// </summary>
internal interface ISceneRenderer
{
    /// <summary>
    /// Paints the tree. The canvas is used as given, so apply any display scale to it before the call.
    /// </summary>
    /// <param name="root">The root, already styled and laid out.</param>
    /// <param name="canvas">The canvas to draw on, whose origin is the window's top left.</param>
    /// <param name="theme">The active theme, used by widget chrome.</param>
    /// <param name="timeMilliseconds">The animation clock for spinners and indeterminate progress.</param>
    void Render(SceneNode root, SKCanvas canvas, SceneTheme theme, double timeMilliseconds = 0);
}

/// <inheritdoc />
internal sealed class SceneRenderer(IBoxPainter boxes, IControlPainter controls, IChromePainter chrome) : ISceneRenderer
{
    /// <inheritdoc />
    public void Render(SceneNode root, SKCanvas canvas, SceneTheme theme, double timeMilliseconds = 0)
        => PaintNode(root, canvas, new ScenePaintContext(theme, timeMilliseconds));

    private void PaintNode(SceneNode node, SKCanvas canvas, ScenePaintContext context)
    {
        if (!node.Visible || !node.IsLaidOut)
        {
            return;
        }

        ComputedStyle style = node.Computed;
        int saved = canvas.Save();
        canvas.Translate((float)node.Frame.X, (float)node.Frame.Y);
        SceneRect box = new(0, 0, node.Frame.Width, node.Frame.Height);
        if (style.Opacity < 1)
        {
            using SKPaint layer = new() { Color = new SKColor(255, 255, 255, (byte)Math.Round(style.Opacity * 255)) };
            canvas.SaveLayer(layer);
        }

        boxes.Paint(canvas, style, box);
        controls.Paint(canvas, node, context);
        chrome.PaintBefore(canvas, node, context);
        bool clip = style.Overflow == SceneOverflowMode.Hidden || node.Kind is SceneWidgetKind.ScrollView or SceneWidgetKind.ListView or SceneWidgetKind.TableView or SceneWidgetKind.Canvas;
        int childSave = canvas.Save();
        if (clip)
        {
            boxes.ClipToPaddingBox(canvas, style, box);
        }

        foreach (SceneNode child in node.PaintOrder)
        {
            PaintNode(child, canvas, context);
        }

        canvas.RestoreToCount(childSave);
        chrome.PaintAfter(canvas, node, context);
        canvas.RestoreToCount(saved);
    }
}
