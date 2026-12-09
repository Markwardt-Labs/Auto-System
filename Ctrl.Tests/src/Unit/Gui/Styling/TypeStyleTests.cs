namespace Markwardt.ControlScript.Tests;

public sealed class TypeStyleTests
{
    private readonly GuiHarness harness = new();

    private readonly SceneBuilder b = new();

    private SceneStyle TypeStyle(SceneWidgetKind kind, string property, object value)
    {
        SceneStyle style = new(string.Empty, new SceneStyleTarget { Kind = kind });
        style.Properties.Set(property, value);
        return style;
    }

    private ComputedStyle Resolve(SceneNode node, SceneTheme? theme = null, SceneStyleSheet? sheet = null)
    {
        harness.Resolver.Resolve(node.Root, theme ?? harness.Theme, sheet);
        return node.Computed;
    }

    private SceneTheme ThemeWith(params SceneStyle[] styles)
        => harness.Theme.Extend("Styled", new Dictionary<string, object>(), styles);

    [Fact]
    public void WidgetDefaultIsTheWeakestLayer()
    {
        SceneNode button = b.Node(SceneWidgetKind.Button, "Go");
        b.Window(button);

        Assert.Equal(6, Resolve(button).CornerRadius.TopLeft);
    }

    [Fact]
    public void ThemeTypeStyleBeatsTheWidgetDefault()
    {
        SceneNode button = b.Node(SceneWidgetKind.Button, "Go");
        b.Window(button);

        ComputedStyle style = Resolve(button, ThemeWith(TypeStyle(SceneWidgetKind.Button, "CornerRadius", 1)));

        Assert.Equal(1, style.CornerRadius.TopLeft);
    }

    [Fact]
    public void TopLevelTypeStyleBeatsTheThemeTypeStyle()
    {
        SceneNode button = b.Node(SceneWidgetKind.Button, "Go");
        b.Window(button);
        SceneStyleSheet sheet = new();
        sheet.TypeStyles.Add(TypeStyle(SceneWidgetKind.Button, "CornerRadius", 2));

        ComputedStyle style = Resolve(button, ThemeWith(TypeStyle(SceneWidgetKind.Button, "CornerRadius", 1)), sheet);

        Assert.Equal(2, style.CornerRadius.TopLeft);
    }

    [Fact]
    public void LocalTypeStyleBeatsTheTopLevelOne()
    {
        SceneNode button = b.Node(SceneWidgetKind.Button, "Go");
        SceneNode window = b.Window(button);
        window.LocalStyles.Add(TypeStyle(SceneWidgetKind.Button, "CornerRadius", 3));
        SceneStyleSheet sheet = new();
        sheet.TypeStyles.Add(TypeStyle(SceneWidgetKind.Button, "CornerRadius", 2));

        ComputedStyle style = Resolve(button, ThemeWith(TypeStyle(SceneWidgetKind.Button, "CornerRadius", 1)), sheet);

        Assert.Equal(3, style.CornerRadius.TopLeft);
    }

    [Fact]
    public void StyleListBeatsEveryTypeStyle()
    {
        SceneStyle named = new("Square");
        named.Properties.Set("CornerRadius", 4);
        SceneNode button = b.Node(SceneWidgetKind.Button, "Go");
        button.Styles.Add(named);
        SceneNode window = b.Window(button);
        window.LocalStyles.Add(TypeStyle(SceneWidgetKind.Button, "CornerRadius", 3));

        Assert.Equal(4, Resolve(button).CornerRadius.TopLeft);
    }

    [Fact]
    public void OwnPropertiesBeatTheStyleList()
    {
        SceneStyle named = new("Square");
        named.Properties.Set("CornerRadius", 4);
        SceneNode button = b.Node(SceneWidgetKind.Button, "Go").With("CornerRadius", 5);
        button.Styles.Add(named);
        b.Window(button);

        Assert.Equal(5, Resolve(button).CornerRadius.TopLeft);
    }

    [Fact]
    public void ActiveStateBlockBeatsOwnPropertiesAndTypeStyleStates()
    {
        SceneStyle typeStyle = TypeStyle(SceneWidgetKind.Button, "Opacity", 0.9);
        typeStyle.State(SceneState.Hover).Set("Opacity", 0.8);
        SceneNode button = b.Node(SceneWidgetKind.Button, "Go").With("Opacity", 0.7);
        button.StateStyle(SceneState.Hover).Set("Opacity", 0.6);
        SceneNode window = b.Window(button);
        window.LocalStyles.Add(typeStyle);

        Assert.Equal(0.7, Resolve(button).Opacity);
        button.Hovered = true;
        Assert.Equal(0.6, Resolve(button).Opacity);
        button.StateStyle(SceneState.Hover).Remove("Opacity");
        Assert.Equal(0.8, Resolve(button).Opacity);
    }

    [Fact]
    public void TypeStyleStateBlocksApplyOnlyWhileActive()
    {
        SceneStyle typeStyle = new(string.Empty, new SceneStyleTarget { Kind = SceneWidgetKind.Button });
        typeStyle.State(SceneState.Hover).Set("Opacity", 0.9);
        SceneNode button = b.Node(SceneWidgetKind.Button, "Go");
        SceneStyleSheet sheet = new();
        sheet.TypeStyles.Add(typeStyle);
        b.Window(button);

        Assert.Equal(1, Resolve(button, sheet: sheet).Opacity);
        button.Hovered = true;
        Assert.Equal(0.9, Resolve(button, sheet: sheet).Opacity);
    }

    [Fact]
    public void LaterTypeStylesOfTheSameScopeWin()
    {
        SceneNode button = b.Node(SceneWidgetKind.Button, "Go");
        b.Window(button);
        SceneStyleSheet sheet = new();
        sheet.TypeStyles.Add(TypeStyle(SceneWidgetKind.Button, "Opacity", 0.2));
        sheet.TypeStyles.Add(TypeStyle(SceneWidgetKind.Button, "Opacity", 0.4));

        Assert.Equal(0.4, Resolve(button, sheet: sheet).Opacity);
    }

    [Fact]
    public void TypeStyleOnlyAffectsItsWidgetKind()
    {
        SceneNode button = b.Node(SceneWidgetKind.Button, "Go");
        SceneNode text = b.Text("x");
        b.Window(b.Column(button, text));
        SceneStyleSheet sheet = new();
        sheet.TypeStyles.Add(TypeStyle(SceneWidgetKind.Button, "Opacity", 0.3));

        Resolve(button, sheet: sheet);

        Assert.Equal(0.3, button.Computed.Opacity);
        Assert.Equal(1, text.Computed.Opacity);
    }

    [Fact]
    public void LocalTypeStyleStaysInsideItsSubtree()
    {
        SceneNode inside = b.Node(SceneWidgetKind.Button, "In");
        SceneNode outside = b.Node(SceneWidgetKind.Button, "Out");
        SceneNode card = b.Column(inside);
        card.ComponentName = "Card";
        card.LocalStyles.Add(TypeStyle(SceneWidgetKind.Button, "Opacity", 0.3));
        b.Window(b.Column(card, outside));

        Resolve(inside);

        Assert.Equal(0.3, inside.Computed.Opacity);
        Assert.Equal(1, outside.Computed.Opacity);
    }

    [Fact]
    public void InnerLocalScopeBeatsOuterLocalScope()
    {
        SceneNode button = b.Node(SceneWidgetKind.Button, "Go");
        SceneNode card = b.Column(button);
        card.LocalStyles.Add(TypeStyle(SceneWidgetKind.Button, "Opacity", 0.3));
        SceneNode window = b.Window(card);
        window.LocalStyles.Add(TypeStyle(SceneWidgetKind.Button, "Opacity", 0.6));

        Assert.Equal(0.3, Resolve(button).Opacity);
    }

    [Fact]
    public void TypeStyleForWindowStylesTheWindowItself()
    {
        SceneNode window = b.Window();
        SceneStyleSheet sheet = new();
        sheet.TypeStyles.Add(TypeStyle(SceneWidgetKind.Window, "Background", "#123456"));

        Assert.Equal(SceneColor.Parse("#123456"), Resolve(window, sheet: sheet).BackgroundColor);
    }

    [Fact]
    public void TypeStyleForAComponentMatchesItsRootByName()
    {
        SceneNode card = b.Column();
        card.ComponentName = "Card";
        SceneNode other = b.Column();
        other.ComponentName = "Panel";
        b.Window(b.Column(card, other));
        SceneStyle style = new(string.Empty, new SceneStyleTarget { Component = "Card" });
        style.Properties.Set("Padding", 7);
        SceneStyleSheet sheet = new();
        sheet.TypeStyles.Add(style);

        Resolve(card, sheet: sheet);

        Assert.Equal(7, card.Computed.Padding.Left);
        Assert.Equal(0, other.Computed.Padding.Left);
    }

    [Fact]
    public void ComponentTypeStyleBeatsKindTypeStyleOfTheSameScopeWhenDeclaredLater()
    {
        SceneNode card = b.Column();
        card.ComponentName = "Card";
        b.Window(card);
        SceneStyle byComponent = new(string.Empty, new SceneStyleTarget { Component = "Card" });
        byComponent.Properties.Set("Opacity", 0.5);
        SceneStyleSheet sheet = new();
        sheet.TypeStyles.Add(TypeStyle(SceneWidgetKind.Column, "Opacity", 0.2));
        sheet.TypeStyles.Add(byComponent);

        Assert.Equal(0.5, Resolve(card, sheet: sheet).Opacity);
    }

    [Fact]
    public void NamedStyleRestrictedToAKindIsNotAppliedWithoutBeingListed()
    {
        SceneStyle primary = new("Primary", new SceneStyleTarget { Kind = SceneWidgetKind.Button });
        primary.Properties.Set("Opacity", 0.5);
        SceneNode button = b.Node(SceneWidgetKind.Button, "Go");
        SceneNode window = b.Window(button);
        window.LocalStyles.Add(primary);

        Assert.False(primary.IsTypeStyle);
        Assert.Equal(1, Resolve(button).Opacity);
        button.Styles.Add(primary);
        Assert.Equal(0.5, Resolve(button).Opacity);
    }

    [Fact]
    public void MatchingTypeStylesListsScopesWeakestFirst()
    {
        SceneNode button = b.Node(SceneWidgetKind.Button, "Go");
        SceneNode window = b.Window(button);
        SceneStyle theme = TypeStyle(SceneWidgetKind.Button, "Opacity", 0.1);
        SceneStyle top = TypeStyle(SceneWidgetKind.Button, "Opacity", 0.2);
        SceneStyle local = TypeStyle(SceneWidgetKind.Button, "Opacity", 0.3);
        window.LocalStyles.Add(local);
        SceneStyleSheet sheet = new();
        sheet.TypeStyles.Add(top);

        IReadOnlyList<SceneScopedStyle> matches = harness.Resolver.MatchingTypeStyles(button, ThemeWith(theme), sheet);

        Assert.Equal([SceneStyleScope.Theme, SceneStyleScope.Application, SceneStyleScope.Local], matches.Select(match => match.Scope).ToArray());
        Assert.Equal([theme, top, local], matches.Select(match => match.Style).ToArray());
    }

    [Fact]
    public void ValidatorReportsANamedStyleUsedOnAWrongWidgetKind()
    {
        SceneStyle primary = new("Primary", new SceneStyleTarget { Kind = SceneWidgetKind.Button });
        SceneNode text = b.Text("x");
        text.Styles.Add(primary);
        SceneNode button = b.Node(SceneWidgetKind.Button, "Go");
        button.Styles.Add(primary);
        SceneNode window = b.Window(text, button);
        StyleValidator validator = new(new StylePartCatalog());

        IReadOnlyList<StyleDiagnostic> diagnostics = validator.Validate(window);

        StyleDiagnostic diagnostic = Assert.Single(diagnostics);
        Assert.Equal("E0416", diagnostic.Code);
        Assert.Equal("Primary", diagnostic.Subject);
        Assert.Contains("Button", diagnostic.Message);
        Assert.Contains("Text", diagnostic.Message);
        Assert.Null(validator.ValidateUse(primary, button));
        Assert.NotNull(validator.ValidateUse(primary, text));
    }

    [Fact]
    public void ValidatorChecksComponentTargetsByName()
    {
        SceneStyle forCard = new("Roomy", new SceneStyleTarget { Component = "Card" });
        SceneNode card = b.Column();
        card.ComponentName = "Card";
        SceneNode plain = b.Column();
        StyleValidator validator = new(new StylePartCatalog());

        Assert.Null(validator.ValidateUse(forCard, card));
        Assert.NotNull(validator.ValidateUse(forCard, plain));
    }

    [Fact]
    public void ThemeCarriesTypeStylesAndAChildThemeAddsToThem()
    {
        SceneStyle baseStyle = TypeStyle(SceneWidgetKind.Button, "Opacity", 0.5);
        SceneStyle childStyle = TypeStyle(SceneWidgetKind.Button, "Opacity", 0.25);
        SceneTheme parent = harness.Theme.Extend("Parent", new Dictionary<string, object>(), [baseStyle]);
        SceneTheme child = parent.Extend("Child", new Dictionary<string, object>(), [childStyle]);
        SceneNode button = b.Node(SceneWidgetKind.Button, "Go");
        b.Window(button);

        Assert.Equal([baseStyle, childStyle], child.EffectiveTypeStyles.ToArray());
        Assert.Equal(0.5, Resolve(button, parent).Opacity);
        Assert.Equal(0.25, Resolve(button, child).Opacity);
    }

    [Fact]
    public void UserDefinedTokensAreReadThroughTheChain()
    {
        SceneTheme brand = harness.Theme.Extend("Brand", new Dictionary<string, object> { ["Brand"] = "#7c3aed", ["Gutter"] = 12.0, ["Tagline"] = "hello" });
        SceneTheme child = brand.Extend("Child", new Dictionary<string, object> { ["Accent"] = "#010203" });

        Assert.Equal(SceneColor.Parse("#7c3aed"), child.Color("Brand"));
        Assert.Equal(12, child.Number("Gutter"));
        Assert.Equal("hello", child.Token("Tagline"));
        Assert.True(child.HasToken("Brand"));
        Assert.False(harness.Theme.HasToken("Brand"));
        Assert.Contains("Brand", child.TokenNames);
        Assert.Contains("Accent", child.TokenNames);
    }

    [Fact]
    public void ChildThemeOverridesTokensOfTheParent()
    {
        SceneTheme ocean = harness.Themes.Dark.Extend("Ocean", new Dictionary<string, object> { ["Accent"] = "#06b6d4" });
        SceneTheme deeper = ocean.Extend("Deeper", new Dictionary<string, object> { ["Accent"] = "#000001" });

        Assert.Equal(SceneColor.Parse("#000001"), deeper.Color("Accent"));
        Assert.Equal(SceneColor.Parse("#06b6d4"), ocean.Color("Accent"));
        Assert.Equal(harness.Themes.Dark.Color("Surface"), deeper.Color("Surface"));
    }

    [Fact]
    public void ThemeFontsAreCollectedExtendedThemesFirst()
    {
        SceneTheme parent = harness.Theme.Extend("Parent", new Dictionary<string, object>(), fonts: ["a.ttf"]);
        SceneTheme child = parent.Extend("Child", new Dictionary<string, object>(), fonts: ["b.ttf"]);

        Assert.Equal(["a.ttf", "b.ttf"], child.EffectiveFonts.ToArray());
    }
}
