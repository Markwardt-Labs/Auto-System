namespace Markwardt.ControlScript.Tests;

public sealed class ThemeManagerTests
{
    private readonly GuiHarness harness = new();

    private readonly SceneBuilder b = new();

    private readonly Mock<IFontCatalog> fonts = new();

    private ThemeManager Create()
        => new(harness.Resolver, fonts.Object, harness.Themes);

    [Fact]
    public void ActiveThemeIsDarkUntilAnotherIsSet()
    {
        ThemeManager manager = Create();

        Assert.Same(harness.Themes.Dark, manager.Active);
    }

    [Fact]
    public void AttachResolvesTheTreeWithTheActiveTheme()
    {
        SceneNode button = b.Node(SceneWidgetKind.Button, "Go");
        SceneNode window = b.Window(button);
        ThemeManager manager = Create();

        manager.Attach(window);

        Assert.Equal(harness.Themes.Dark.Color("Surface"), button.Computed.BackgroundColor);
        Assert.Contains(window, manager.Roots);
    }

    [Fact]
    public void SwitchingTheThemeResolvesEveryAttachedTreeAgain()
    {
        SceneNode first = b.Node(SceneWidgetKind.Button, "A");
        SceneNode second = b.Node(SceneWidgetKind.Button, "B");
        SceneNode windowOne = b.Window(first);
        SceneNode windowTwo = b.Window(second);
        ThemeManager manager = Create();
        manager.Attach(windowOne);
        manager.Attach(windowTwo);
        SceneStyle roundButtons = new(string.Empty, new SceneStyleTarget { Kind = SceneWidgetKind.Button });
        roundButtons.Properties.Set("CornerRadius", 999);
        SceneTheme ocean = harness.Themes.Light.Extend("Ocean", new Dictionary<string, object> { ["Accent"] = "#06b6d4" }, [roundButtons]);
        windowOne.MarkClean();
        windowTwo.MarkClean();

        manager.SetTheme(ocean);

        Assert.Same(ocean, manager.Active);
        Assert.Equal(999, first.Computed.CornerRadius.TopLeft);
        Assert.Equal(999, second.Computed.CornerRadius.TopLeft);
        Assert.Equal(harness.Themes.Light.Color("Surface"), second.Computed.BackgroundColor);
        Assert.Equal(harness.Themes.Light.Color("Background"), windowTwo.Computed.BackgroundColor);
        Assert.True(windowOne.IsDirty);
        Assert.True(windowTwo.IsDirty);
    }

    [Fact]
    public void SwitchingBackRemovesTheThemeTypeStyles()
    {
        SceneNode button = b.Node(SceneWidgetKind.Button, "A");
        SceneNode window = b.Window(button);
        ThemeManager manager = Create();
        manager.Attach(window);
        SceneStyle roundButtons = new(string.Empty, new SceneStyleTarget { Kind = SceneWidgetKind.Button });
        roundButtons.Properties.Set("CornerRadius", 999);

        manager.SetTheme(harness.Themes.Dark.Extend("Round", new Dictionary<string, object>(), [roundButtons]));
        Assert.Equal(999, button.Computed.CornerRadius.TopLeft);
        manager.SetTheme(harness.Themes.Dark);

        Assert.Equal(6, button.Computed.CornerRadius.TopLeft);
    }

    [Fact]
    public void ThemeFontsOfTheWholeChainAreLoadedAndFailuresReported()
    {
        fonts.Setup(catalog => catalog.Load("~/Fonts/A.ttf")).Returns("A");
        fonts.Setup(catalog => catalog.Load("/missing.ttf")).Returns((string?)null);
        SceneTheme parent = harness.Themes.Dark.Extend("Parent", new Dictionary<string, object>(), fonts: ["~/Fonts/A.ttf"]);
        SceneTheme child = parent.Extend("Child", new Dictionary<string, object>(), fonts: ["/missing.ttf"]);
        ThemeManager manager = Create();

        IReadOnlyList<string> failed = manager.SetTheme(child);

        Assert.Equal(["/missing.ttf"], failed.ToArray());
        fonts.Verify(catalog => catalog.Load("~/Fonts/A.ttf"), Times.Once);
    }

    [Fact]
    public void ChangedEventFiresAfterResolving()
    {
        SceneNode button = b.Node(SceneWidgetKind.Button, "A");
        SceneNode window = b.Window(button);
        ThemeManager manager = Create();
        manager.Attach(window);
        SceneColor? seen = null;
        manager.Changed += _ => seen = button.Computed.BackgroundColor;

        manager.SetTheme(harness.Themes.Light);

        Assert.Equal(harness.Themes.Light.Color("Surface"), seen);
    }

    [Fact]
    public void DetachedTreesAreNotResolvedAgain()
    {
        SceneNode button = b.Node(SceneWidgetKind.Button, "A");
        SceneNode window = b.Window(button);
        ThemeManager manager = Create();
        manager.Attach(window);

        Assert.True(manager.Detach(window));
        manager.SetTheme(harness.Themes.Light);

        Assert.False(manager.Detach(window));
        Assert.Equal(harness.Themes.Dark.Color("Surface"), button.Computed.BackgroundColor);
    }

    [Fact]
    public void AttachedTreesKeepTheirTopLevelStylesAcrossSwitches()
    {
        SceneNode button = b.Node(SceneWidgetKind.Button, "A");
        SceneNode window = b.Window(button);
        SceneStyle top = new(string.Empty, new SceneStyleTarget { Kind = SceneWidgetKind.Button });
        top.Properties.Set("Opacity", 0.5);
        SceneStyleSheet sheet = new();
        sheet.TypeStyles.Add(top);
        ThemeManager manager = Create();
        manager.Attach(window, sheet);

        manager.SetTheme(harness.Themes.Light);

        Assert.Equal(0.5, button.Computed.Opacity);
    }
}
