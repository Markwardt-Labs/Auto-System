namespace Markwardt.ControlScript.Tests;

/// <summary>
/// An offscreen platform, window, scene, mocked observer and real controller wired together for tests.
/// </summary>
internal sealed class PlatformHarness : IDisposable
{
    public PlatformHarness(SceneNode root, int width = 400, int height = 300, PlatformWindowOptions? options = null)
    {
        Root = root;
        Services = new GuiServices(measurer: new FakeTextMeasurer());
        Platform = new OffscreenPlatform();
        Window = Platform.CreateWindow(options ?? new PlatformWindowOptions { Width = width, Height = height });
        Observer = new Mock<IWindowObserver>();
        Controller = new IWindowController.Factory(Services).Create(Platform, Window, root, Observer.Object);
        Controller.Render();
    }

    public SceneNode Root { get; }

    public GuiServices Services { get; }

    public OffscreenPlatform Platform { get; }

    public IOffscreenWindow Window { get; }

    public Mock<IWindowObserver> Observer { get; }

    public IWindowController Controller { get; }

    public (double X, double Y) Center(SceneNode node)
        => (node.Bounds.X + (node.Bounds.Width / 2), node.Bounds.Y + (node.Bounds.Height / 2));

    public void Click(SceneNode node, MouseButton button = MouseButton.Left, int clickCount = 1, ModifierKey modifiers = ModifierKey.None)
    {
        (double x, double y) = Center(node);
        Window.InjectClick(x, y, button, clickCount, modifiers);
    }

    public void Move(SceneNode node)
    {
        (double x, double y) = Center(node);
        Window.InjectPointerMove(x, y);
    }

    public void Focus(SceneNode node)
    {
        Click(node);
        Controller.Render();
    }

    public void Type(string text)
        => Window.InjectText(text);

    public void Press(Key key, ModifierKey modifiers = ModifierKey.None)
        => Window.InjectKey(key, modifiers);

    public void Dispose()
    {
        Controller.Dispose();
        Platform.Dispose();
    }
}
