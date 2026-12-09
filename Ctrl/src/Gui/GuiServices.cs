namespace Markwardt.ControlScript;

/// <summary>
/// Wires the default implementations of the GUI foundation (fonts, text, themes, style resolution, layout, input helpers, rendering, inspection) into one set that a host or a test can use directly or take parts of.
/// </summary>
internal sealed class GuiServices
{
    /// <summary>
    /// Creates the default service set.
    /// </summary>
    /// <param name="metrics">The widget metrics, or null for the defaults.</param>
    /// <param name="measurer">A text measurer to use instead of the Skia-backed one, or null.</param>
    public GuiServices(SceneMetrics? metrics = null, ITextMeasurer? measurer = null)
    {
        Metrics = metrics ?? new SceneMetrics();
        Themes = new ThemeCatalog();
        FontCatalog = new FontCatalog();
        Fonts = new FontProvider(FontCatalog);
        Measurer = measurer ?? new TextMeasurer(Fonts);
        TextLayouter = new TextLayouter(Measurer);
        Images = new ImageProvider();
        Geometry = new WidgetGeometry(TextLayouter, Metrics);
        PropertyCatalog = new StylePropertyCatalog();
        PartCatalog = new StylePartCatalog();
        StyleResolver = new StyleResolver(new WidgetStyleDefaults(Metrics), PropertyCatalog, PartCatalog);
        StyleValidator = new StyleValidator(PartCatalog);
        ThemeManager = new ThemeManager(StyleResolver, FontCatalog, Themes);
        LayoutEngine = new LayoutEngine(new LayoutAlgorithmSelector(new FlexEngine()), TextLayouter, Images, Geometry, Metrics);
        HitTester = new HitTester(Geometry);
        Focus = new FocusManager();
        Interaction = new InteractionTracker(HitTester, Focus);
        ITextPainter textPainter = new TextPainter(Fonts, Measurer);
        ICanvasPainter canvasPainter = new CanvasPainter(Fonts, Measurer, Images);
        IBoxPainter boxPainter = new BoxPainter();
        Renderer = new SceneRenderer(boxPainter, new ControlPainter(TextLayouter, textPainter, Geometry, Images, boxPainter, Metrics), new ChromePainter(TextLayouter, textPainter, Geometry, canvasPainter, boxPainter, Metrics));
        Offscreen = new OffscreenRenderer(StyleResolver, LayoutEngine, Renderer, Themes);
        Inspector = new SceneInspector();
        Query = new SceneQuery();
        Reconciler = new SceneReconciler();
    }

    /// <summary>
    /// Gets the widget metrics.
    /// </summary>
    public SceneMetrics Metrics { get; }

    /// <summary>
    /// Gets the built-in themes.
    /// </summary>
    public IThemeCatalog Themes { get; }

    /// <summary>
    /// Gets the catalog of fonts loaded from files by themes.
    /// </summary>
    public IFontCatalog FontCatalog { get; }

    /// <summary>
    /// Gets the table of the parts of each widget.
    /// </summary>
    public IStylePartCatalog PartCatalog { get; }

    /// <summary>
    /// Gets the validator for style errors (<c>E0416</c>).
    /// </summary>
    public IStyleValidator StyleValidator { get; }

    /// <summary>
    /// Gets the holder of the active theme.
    /// </summary>
    public IThemeManager ThemeManager { get; }

    /// <summary>
    /// Gets the font provider.
    /// </summary>
    public IFontProvider Fonts { get; }

    /// <summary>
    /// Gets the text measurer.
    /// </summary>
    public ITextMeasurer Measurer { get; }

    /// <summary>
    /// Gets the text layouter.
    /// </summary>
    public ITextLayouter TextLayouter { get; }

    /// <summary>
    /// Gets the image provider.
    /// </summary>
    public IImageProvider Images { get; }

    /// <summary>
    /// Gets the widget chrome geometry.
    /// </summary>
    public IWidgetGeometry Geometry { get; }

    /// <summary>
    /// Gets the style property catalog.
    /// </summary>
    public IStylePropertyCatalog PropertyCatalog { get; }

    /// <summary>
    /// Gets the style resolver.
    /// </summary>
    public IStyleResolver StyleResolver { get; }

    /// <summary>
    /// Gets the layout engine.
    /// </summary>
    public ILayoutEngine LayoutEngine { get; }

    /// <summary>
    /// Gets the hit tester.
    /// </summary>
    public IHitTester HitTester { get; }

    /// <summary>
    /// Gets the focus manager.
    /// </summary>
    public IFocusManager Focus { get; }

    /// <summary>
    /// Gets the interaction tracker. It holds per-window state, so a host creating several windows should construct one per window from <see cref="HitTester" /> and <see cref="Focus" />.
    /// </summary>
    public IInteractionTracker Interaction { get; }

    /// <summary>
    /// Gets the scene renderer.
    /// </summary>
    public ISceneRenderer Renderer { get; }

    /// <summary>
    /// Gets the offscreen renderer.
    /// </summary>
    public IOffscreenRenderer Offscreen { get; }

    /// <summary>
    /// Gets the scene inspector.
    /// </summary>
    public ISceneInspector Inspector { get; }

    /// <summary>
    /// Gets the scene query helpers.
    /// </summary>
    public ISceneQuery Query { get; }

    /// <summary>
    /// Gets the scene reconciler.
    /// </summary>
    public ISceneReconciler Reconciler { get; }
}
