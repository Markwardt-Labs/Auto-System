namespace Markwardt.ControlScript.Tests;

public sealed class StyleExtendsAnalysisTests
{
    private readonly LanguageFeatureFixture features = new();

    private readonly string bases = "style Rounded\n  CornerRadius: 8\n  Hover\n    Opacity: 0.9\n\nstyle Primary for Button extends Rounded\n  Color: #ffffff\n\n";

    [Theory]
    [InlineData("style Danger for Button extends Primary\n  Color: #ff0000\n")]
    [InlineData("style Danger extends Primary\n")]
    [InlineData("style Pill extends Rounded, Primary\n")]
    [InlineData("style for Button extends Rounded\n")]
    [InlineData("window Main\n  Button \"a\"\n    Style: [Rounded, Primary]\n")]
    [InlineData("style Danger extends Primary\nwindow Main\n  Button \"a\"\n    Style: Danger\n")]
    [InlineData("window Main\n  style Local extends Rounded\n    Padding: 1\n  style Later extends Local\n  Button \"a\"\n    Style: Later\n")]
    [InlineData("window Main\n  Button \"a\"\n    Style: Late\n\nstyle Late extends Later\nstyle Later for Button\n  Padding: 1\n")]
    [InlineData("theme Sea\n  style for Button extends Rounded\n")]
    public async Task Named_styles_can_be_built_from_named_styles(string text)
        => await features.Clean(bases + text);

    [Theory]
    [InlineData("function Helper() => 1\nstyle S extends Helper\n", "E0420", "is a function and not a named style")]
    [InlineData("theme Sea\n  Accent: #000000\n\nstyle S extends Sea\n", "E0420", "is a theme and not a named style")]
    [InlineData("component Panel()\n  Row\n\nstyle S extends Panel\n", "E0420", "is a component")]
    [InlineData("style S extends Button\n", "E0420", "a type style has no name")]
    [InlineData("style S extends Window\n", "E0420", "not a named style")]
    [InlineData("style S extends Roundd\n", "E0201", "did you mean 'Rounded'?")]
    [InlineData("style S extends S\n", "E0420", "S -> S")]
    public async Task A_base_that_is_not_a_named_style_is_reported(string text, string code, string fragment)
        => await features.Single(bases + text, code, fragment);

    [Fact]
    public async Task A_local_style_extends_only_the_local_styles_above_it()
        => await features.Single("window Main\n  style First extends Second\n  style Second\n    Padding: 1\n  Button \"a\"\n    Style: First\n", "E0201", "declared further down");

    [Fact]
    public async Task Every_style_of_a_cycle_is_reported_and_no_style_outside_it()
    {
        IReadOnlyList<Diagnostic> diagnostics = await features.Fixture.Diagnostics("style A extends B\nstyle B extends C\nstyle C extends A\nstyle D extends A\nwindow Main\n  Button \"a\"\n    Style: D\n");
        Assert.Equal([1, 2, 3], diagnostics.Select(diagnostic => diagnostic.Span.Line));
        Assert.All(diagnostics, diagnostic => Assert.Equal("E0420", diagnostic.Code));
        Assert.Contains("A -> B -> C -> A", diagnostics[0].Message);
    }

    [Fact]
    public async Task A_base_of_another_module_is_checked()
    {
        await features.Single(LanguageFeatureFixture.Import + "style S extends Kit.Ocean\n", "E0420", "is a theme");
        await features.Single("import Card from \"Kit.ctrl\"\nstyle S extends Card\n", "E0420", "is a component");
    }

    [Theory]
    [InlineData("style S for Input extends Primary\n", "the base 'Primary' is for Button, but this style is for Input")]
    [InlineData("style Field for Input\n  Padding: 1\nstyle S extends Primary, Field\n", "the base 'Field' is for Input, but this style is for Button")]
    [InlineData("style Middle extends Primary\nstyle S for Input extends Middle\n", "is for Button")]
    [InlineData("style for Input extends Primary\n", "is for Button")]
    [InlineData("window Main\n  Input\n    Style: Primary\n", "the style 'Primary' is for Button")]
    [InlineData("style Danger extends Primary\nwindow Main\n  Input\n    Style: [Rounded, Danger]\n", "the style 'Danger' is for Button")]
    [InlineData("style Danger extends Primary\nwindow Main\n  Style: Danger\n", "cannot be used on a Window")]
    [InlineData("window Main\n  Input\n    Style: Late\n\nstyle Late extends Primary\n", "the style 'Late' is for Button")]
    [InlineData("window Main\n  style Local extends Primary\n  Input\n    Style: Local\n", "the style 'Local' is for Button")]
    public async Task The_restriction_of_a_base_is_inherited_and_conflicts_are_reported(string text, string fragment)
        => await features.Single(bases + text, "E0416", fragment);

    [Theory]
    [InlineData("style Tracked\n  Track\n    Height: 4\nstyle S for Button extends Tracked\n", "styles the part 'Track', which is not a part of Button")]
    [InlineData("style Tracked\n  Track\n    Height: 4\nstyle Middle extends Tracked\nstyle S for Button extends Middle\n", "styles the part 'Track'")]
    [InlineData("style Tracked\n  Track\n    Height: 4\nstyle S extends Primary, Tracked\n", "styles the part 'Track'")]
    [InlineData("style S extends Primary\n  Track\n    Height: 4\n", "Track")]
    public async Task Parts_of_the_style_and_of_its_bases_are_checked_against_the_widget(string text, string fragment)
        => await features.Single(bases + text, "E0416", fragment);

    [Fact]
    public async Task Parts_inherited_for_a_widget_that_has_them_are_accepted()
        => await features.Clean("style Tracked\n  Track\n    Height: 4\nstyle S for Slider extends Tracked\nwindow Main\n  Slider\n    Style: S\n");

    [Theory]
    [InlineData("window Main\n  Input\n    Style: Kit.Primary\n", "the style 'Kit.Primary' is for Button")]
    [InlineData("style S extends Kit.Primary\nwindow Main\n  Input\n    Style: S\n", "the style 'S' is for Button")]
    [InlineData("style S for Input extends Kit.Primary\n", "the base 'Kit.Primary' is for Button")]
    [InlineData("style S for Button extends Kit.Tracked\n", "styles the part 'Track'")]
    [InlineData("window Main\n  Button \"a\"\n    Style: Kit.Wide\n", "the style 'Kit.Wide' is for Badge")]
    [InlineData("component Badge2()\n  Row\nstyle Mine for Badge2\n  Padding: 1\nstyle S extends Mine, Kit.Wide\n", "is for Badge, but this style is for Badge2")]
    public async Task Restrictions_cross_modules(string text, string fragment)
        => await features.Single(LanguageFeatureFixture.Import + text, "E0416", fragment);

    [Fact]
    public async Task The_same_component_under_two_names_is_one_restriction()
        => await features.Clean(LanguageFeatureFixture.Import + "import Badge as Mark from \"Kit.ctrl\"\nstyle S for Mark extends Kit.Wide\n");

    [Fact]
    public async Task A_base_expression_is_checked_once_where_it_is_declared()
    {
        features.Fixture.Source.Add("/app/Base.ctrl", "private constant radius = 4\nstyle Soft\n  CornerRadius: radius\n");
        await features.Clean("import Soft from \"Base\"\nstyle S extends Soft\n");
    }
}
