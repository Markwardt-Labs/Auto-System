namespace Markwardt.ControlScript.Tests;

public sealed class StyleResolverTests
{
    private readonly GuiHarness harness = new();

    private readonly SceneBuilder b = new();

    private ComputedStyle Resolve(SceneNode node)
    {
        harness.Resolver.Resolve(node.Root, harness.Theme);
        return node.Computed;
    }

    [Fact]
    public void ThemeDefaultsApplyWhenNothingElseIsSet()
    {
        SceneNode button = b.Node(SceneWidgetKind.Button, "Go");
        b.Window(button);

        ComputedStyle style = Resolve(button);

        Assert.Equal(harness.Theme.Color("Surface"), style.BackgroundColor);
        Assert.Equal(harness.Theme.Color("Text"), style.Color);
        Assert.Equal(6, style.CornerRadius.TopLeft);
        Assert.Equal(14, style.Padding.Left);
    }

    [Fact]
    public void OwnPropertiesBeatStylesAndDefaults()
    {
        SceneStyle style = new("Primary");
        style.Properties.Set("Background", "#111111");
        style.Properties.Set("CornerRadius", 2);
        SceneNode button = b.Node(SceneWidgetKind.Button, "Go").With("Background", "#222222");
        button.Styles.Add(style);
        b.Window(button);

        ComputedStyle computed = Resolve(button);

        Assert.Equal(SceneColor.Parse("#222222"), computed.BackgroundColor);
        Assert.Equal(2, computed.CornerRadius.TopLeft);
    }

    [Fact]
    public void LaterStylesWinOverEarlierOnes()
    {
        SceneStyle first = new("First");
        first.Properties.Set("Opacity", 0.2);
        first.Properties.Set("Grow", 1);
        SceneStyle second = new("Second");
        second.Properties.Set("Opacity", 0.7);
        SceneNode node = b.Row();
        node.Styles.Add(first);
        node.Styles.Add(second);
        b.Window(node);

        ComputedStyle computed = Resolve(node);

        Assert.Equal(0.7, computed.Opacity);
        Assert.Equal(1, computed.Grow);
    }

    [Fact]
    public void ActiveStateBlockBeatsOwnProperties()
    {
        SceneNode button = b.Node(SceneWidgetKind.Button, "Go").With("Background", "#222222");
        button.StateStyle(SceneState.Hover).Set("Background", "#333333");
        b.Window(button);

        Assert.Equal(SceneColor.Parse("#222222"), Resolve(button).BackgroundColor);
        button.Hovered = true;
        Assert.Equal(SceneColor.Parse("#333333"), Resolve(button).BackgroundColor);
    }

    [Fact]
    public void StyleStateBlocksApplyAboveOwnProperties()
    {
        SceneStyle style = new("Hoverable");
        style.State(SceneState.Hover).Set("Opacity", 0.9);
        SceneNode row = b.Row().With("Opacity", 0.5);
        row.Styles.Add(style);
        b.Window(row);

        Assert.Equal(0.5, Resolve(row).Opacity);
        row.Hovered = true;
        Assert.Equal(0.9, Resolve(row).Opacity);
    }

    [Fact]
    public void DisabledBlockOutranksHoverAndSuppressesPointerStates()
    {
        SceneNode button = b.Node(SceneWidgetKind.Button, "Go");
        button.StateStyle(SceneState.Hover).Set("Opacity", 0.9);
        button.StateStyle(SceneState.Disabled).Set("Opacity", 0.4);
        button.Enabled = false;
        button.Hovered = true;
        b.Window(button);

        Assert.Equal(0.4, Resolve(button).Opacity);
    }

    [Fact]
    public void PressedAndFocusedAndSelectedStatesApply()
    {
        SceneNode row = b.Row();
        row.StateStyle(SceneState.Pressed).Set("Grow", 2);
        row.StateStyle(SceneState.Focused).Set("BorderWidth", 3);
        row.StateStyle(SceneState.Selected).Set("Shrink", 0);
        row.Pressed = true;
        row.Focused = true;
        row.Selected = true;
        b.Window(row);

        ComputedStyle style = Resolve(row);

        Assert.Equal(2, style.Grow);
        Assert.Equal(3, style.BorderWidth);
        Assert.Equal(0, style.Shrink);
    }

    [Fact]
    public void TextPropertiesInheritButOthersDoNot()
    {
        SceneNode text = b.Text("x");
        SceneNode column = b.Column(text).With("Color", "#abcdef").With("FontSize", 30).With("FontWeight", "Bold").With("Padding", 9).With("Opacity", 0.5);
        b.Window(column);

        ComputedStyle style = Resolve(text);

        Assert.Equal(SceneColor.Parse("#abcdef"), style.Color);
        Assert.Equal(30, style.FontSize);
        Assert.Equal(700, style.FontWeight);
        Assert.Equal(default, style.Padding);
        Assert.Equal(1, style.Opacity);
    }

    [Fact]
    public void ChildOverridesInheritedValue()
    {
        SceneNode text = b.Text("x").With("FontSize", 11);
        b.Window(b.Column(text).With("FontSize", 30));

        Assert.Equal(11, Resolve(text).FontSize);
    }

    [Fact]
    public void RootTextStyleComesFromTheTheme()
    {
        SceneNode window = b.Window();

        ComputedStyle style = Resolve(window);

        Assert.Equal(harness.Theme.Color("Text"), style.Color);
        Assert.Equal(20, style.FontSize);
        Assert.Equal(harness.Theme.Color("Background"), style.BackgroundColor);
    }

    [Fact]
    public void DerivedThemeOverridesTokensAndKeepsTheRest()
    {
        SceneTheme ocean = harness.Themes.Dark.Extend("Ocean", new Dictionary<string, object> { ["Accent"] = "#06b6d4", ["CornerRadius"] = 8 });

        Assert.Equal(SceneColor.Parse("#06b6d4"), ocean.Color("Accent"));
        Assert.Equal(8, ocean.Number("CornerRadius"));
        Assert.Equal(harness.Themes.Dark.Color("Surface"), ocean.Color("Surface"));
        Assert.Equal("Dark", ocean.Parent!.Name);
        SceneTheme deeper = ocean.Extend("Deeper", new Dictionary<string, object> { ["Surface"] = "#000000" });
        Assert.Equal(SceneColor.Parse("#06b6d4"), deeper.Color("Accent"));
        Assert.Equal(SceneColor.Parse("#000000"), deeper.Color("Surface"));
    }

    [Fact]
    public void ResolverUsesTheGivenThemeTokens()
    {
        SceneTheme ocean = harness.Themes.Dark.Extend("Ocean", new Dictionary<string, object> { ["Accent"] = "#06b6d4" });
        SceneNode button = b.Node(SceneWidgetKind.Button, "Go").With("Variant", "Primary");
        b.Window(button);

        harness.Resolver.Resolve(button.Root, ocean);

        Assert.Equal(SceneColor.Parse("#06b6d4"), button.Computed.BackgroundColor);
    }

    [Fact]
    public void BuiltInThemesAreDarkAndLightWithTheDocumentedTokens()
    {
        string[] tokens = ["Background", "Surface", "SurfaceAlternate", "Text", "TextMuted", "Accent", "AccentText", "Border", "Danger", "Warning", "Success", "CornerRadius", "Spacing", "FontSize", "Font", "MonospaceFont"];

        foreach (SceneTheme theme in new[] { harness.Themes.Dark, harness.Themes.Light })
        {
            foreach (string token in tokens)
            {
                Assert.NotNull(theme.Token(token));
            }
        }

        Assert.Same(harness.Themes.Light, harness.Themes.Find("Light"));
        Assert.Null(harness.Themes.Find("Nope"));
    }

    [Fact]
    public void ButtonVariantsSelectDifferentDefaults()
    {
        SceneNode flat = b.Node(SceneWidgetKind.Button, "a").With("Variant", "Flat");
        SceneNode danger = b.Node(SceneWidgetKind.Button, "b").With("Variant", "Danger");
        b.Window(flat, danger);

        harness.Resolver.Resolve(flat.Root, harness.Theme);

        Assert.True(flat.Computed.BackgroundColor!.Value.IsTransparent);
        Assert.Equal(harness.Theme.Color("Danger"), danger.Computed.BackgroundColor);
    }

    [Fact]
    public void ShorthandsExpandAndVariantsOverrideInOrder()
    {
        SceneNode node = b.Row().With("Margin", new[] { 1.0, 2.0, 3.0, 4.0 }).With("MarginLeft", 9).With("Gap", 5).With("ColumnGap", 6);
        b.Window(node);

        ComputedStyle style = Resolve(node);

        Assert.Equal(new SceneInsets(1, 2, 3, 9), style.Margin);
        Assert.Equal(5, style.RowGap);
        Assert.Equal(6, style.ColumnGap);
    }

    [Fact]
    public void ValuesConvertFromScriptFriendlyForms()
    {
        SceneNode node = b.Row()
            .With("Width", "40%").With("Height", "Automatic").With("Justify", "SpaceBetween").With("Cursor", "Pointer")
            .With("CornerRadius", new[] { 1.0, 2.0, 3.0, 4.0 }).With("Font", new[] { "Mono", "Sans" }).With("Transition", new object[] { 150, "Linear" });
        b.Window(node);

        ComputedStyle style = Resolve(node);

        Assert.Equal(SceneLength.OfPercent(40), style.Width);
        Assert.True(style.Height.IsAutomatic);
        Assert.Equal(SceneJustification.SpaceBetween, style.Justify);
        Assert.Equal(SceneCursorShape.Pointer, style.Cursor);
        Assert.Equal(new SceneCornerRadii(1, 2, 3, 4), style.CornerRadius);
        Assert.Equal(["Mono", "Sans"], style.Font.ToArray());
        Assert.Equal(new SceneTransition(150, SceneEasing.Linear), style.Transition);
    }

    [Fact]
    public void InvalidValuesAreRejected()
    {
        SceneNode node = b.Row();

        Assert.Throws<ArgumentException>(() => node.Properties.Set("Align", "Sideways"));
        Assert.Throws<ArgumentException>(() => node.Properties.Set("Background", 5));
        Assert.Throws<FormatException>(() => node.Properties.Set("Color", "#12"));
    }

    [Fact]
    public void ClearingAPropertyRestoresTheDefault()
    {
        SceneNode node = b.Row().With("Grow", 3);
        b.Window(node);
        Assert.Equal(3, Resolve(node).Grow);

        node.Properties.Set("Grow", null);

        Assert.Equal(0, Resolve(node).Grow);
    }

    [Fact]
    public void ColorOperationsBehaveLikeTheLibrary()
    {
        SceneColor red = SceneColor.Parse("#ff0000");

        Assert.Equal("#ff0000", red.ToHexadecimal());
        Assert.Equal("#00000040", SceneColor.Parse("#00000040").ToHexadecimal());
        Assert.Equal(SceneColor.Parse("#ffffff"), SceneColor.Parse("#fff"));
        Assert.Equal(128, red.WithAlpha(0.5).A);
        Assert.Equal(SceneColor.Parse("#800080"), red.Mix(SceneColor.Parse("#0000ff"), 0.5));
        Assert.True(red.Lighten(0.2).G > 0);
        Assert.True(SceneColor.Parse("#808080").Darken(0.2).R < 128);
        Assert.Equal(SceneColor.Parse("#00ff00"), SceneColor.FromHsl(120, 1, 0.5));
    }
}
