namespace Markwardt.ControlScript.Tests;

/// <summary>
/// Wires the style resolver, layout engine and geometry with the fake text measurer (font size 20, so a character is 10 wide and a line 25 high).
/// </summary>
internal sealed class GuiHarness
{
    /// <summary>
    /// Initializes the harness.
    /// </summary>
    /// <param name="fontSize">The base font size of the theme.</param>
    public GuiHarness(double fontSize = 20)
    {
        Themes = new ThemeCatalog();
        Theme = Themes.Dark.Extend("Test", new Dictionary<string, object> { ["FontSize"] = fontSize });
        Metrics = new SceneMetrics();
        Layouter = new TextLayouter(new FakeTextMeasurer());
        Images = new Mock<IImageProvider>().Object;
        Geometry = new WidgetGeometry(Layouter, Metrics);
        Resolver = new StyleResolver(new WidgetStyleDefaults(), new StylePropertyCatalog());
        Engine = new LayoutEngine(new LayoutAlgorithmSelector(new FlexEngine()), Layouter, Images, Geometry, Metrics);
    }

    /// <summary>
    /// Gets the built-in themes.
    /// </summary>
    public IThemeCatalog Themes { get; }

    /// <summary>
    /// Gets the theme used by the harness.
    /// </summary>
    public SceneTheme Theme { get; }

    /// <summary>
    /// Gets the widget metrics.
    /// </summary>
    public SceneMetrics Metrics { get; }

    /// <summary>
    /// Gets the text layouter over the fake measurer.
    /// </summary>
    public ITextLayouter Layouter { get; }

    /// <summary>
    /// Gets the image provider, a mock that knows no images.
    /// </summary>
    public IImageProvider Images { get; }

    /// <summary>
    /// Gets the widget geometry.
    /// </summary>
    public IWidgetGeometry Geometry { get; }

    /// <summary>
    /// Gets the style resolver.
    /// </summary>
    public IStyleResolver Resolver { get; }

    /// <summary>
    /// Gets the layout engine.
    /// </summary>
    public ILayoutEngine Engine { get; }

    /// <summary>
    /// Resolves styles and lays out a tree.
    /// </summary>
    /// <param name="root">The root node.</param>
    /// <param name="width">The window width.</param>
    /// <param name="height">The window height.</param>
    /// <param name="styles">The styles.</param>
    public void Layout(SceneNode root, double width, double height, SceneStyleSheet? styles = null)
    {
        Resolver.Resolve(root, Theme, styles);
        Engine.Layout(root, width, height);
    }
}
