namespace Markwardt.ControlScript.Tests;

public sealed class QualifiedNameAnalysisTests
{
    private readonly LanguageFeatureFixture features = new();

    [Theory]
    [InlineData("window Main\n  Kit.Card(\"Disks\")\n    Text \"body\"\n")]
    [InlineData("window Main\n  Kit.Card \"Disks\"\n    slot Header\n      Text \"h\"\n")]
    [InlineData("window Main\n  Kit.Badge(label: \"Disks\") => Print(1)\n")]
    [InlineData("window Main\n  Kit.Card(\"Disks\")\n    Width: 300\n")]
    [InlineData("style for Kit.Card\n  Padding: 1\n")]
    [InlineData("style Roomy for Kit.Badge\n  Padding: 1\n")]
    [InlineData("style Pill extends Kit.Rounded\n")]
    [InlineData("style for Button extends Kit.Primary\n")]
    [InlineData("theme Sea extends Kit.Ocean\n  Accent: #000000\n")]
    [InlineData("state shade: Kit.Shade = .Light\nfunction Main(item: Kit.Item)\n  Print(shade, item.Name)\n")]
    [InlineData("window Main\n  Button \"Go\" => Kit.Confirm.Ask(\"sure\", count: 2)\n")]
    [InlineData("function Main()\n  Print(Kit.Pick(shade => shade == .Light))\n")]
    public async Task Qualified_names_resolve_wherever_a_declaration_names_something(string text)
        => await features.Clean(LanguageFeatureFixture.Import + text);

    [Fact]
    public async Task Imported_signatures_keep_the_declaration_of_types_that_are_not_imported()
    {
        await features.Clean("import Pick from \"Kit.ctrl\"\nfunction Main()\n  Print(Pick(shade => shade == .Light))\n");
        await features.Single("import Pick from \"Kit.ctrl\"\nfunction Main()\n  Print(Pick(shade => shade == .Lihgt))\n", "E0204", "did you mean 'Light'?");
    }

    [Theory]
    [InlineData("window Main\n  Kti.Card(\"a\")\n", "E0201", "unknown module alias 'Kti'", "Kti")]
    [InlineData("window Main\n  Kit.Crad(\"a\")\n", "E0201", "did you mean 'Card'?", "Crad")]
    [InlineData("window Main\n  Kit.Secret()\n", "E0201", "'Secret' is private to Kit.ctrl", "Secret")]
    [InlineData("window Main\n  Kit.Rounded\n", "E0201", "is a style, not a component", "Rounded")]
    [InlineData("window Main\n  Kit.Pick\n", "E0201", "is a function, not a component", "Pick")]
    [InlineData("window Main\n  Kit.Card.More\n", "E0201", "'Card' is not a module alias", "Card")]
    [InlineData("style for Kit.Crad\n  Padding: 1\n", "E0201", "did you mean 'Card'?", "Crad")]
    [InlineData("style S for Kit.Pick\n  Padding: 1\n", "E0201", "unknown widget 'Kit.Pick'", "Pick")]
    [InlineData("style S extends Kit.Ruonded\n", "E0201", "did you mean 'Rounded'?", "Ruonded")]
    [InlineData("style S extends Kit.Hidden\n", "E0201", "'Hidden' is private to Kit.ctrl", "Hidden")]
    [InlineData("style S extends Other.Rounded\n", "E0201", "unknown module alias 'Other'", "Other")]
    [InlineData("theme Sea extends Kit.Ocaen\n  Accent: #000000\n", "E0201", "did you mean 'Ocean'?", "Ocaen")]
    [InlineData("theme Sea extends Kit.Rounded\n  Accent: #000000\n", "E0201", "unknown theme 'Kit.Rounded'", "Rounded")]
    [InlineData("function Main()\n  Print(Kit.Pickk)\n", "E0201", "exports no 'Pickk'", "Pickk")]
    [InlineData("state shade: Kit.Shad = 1\n", "E0201", "did you mean 'Shade'?", "Shad")]
    public async Task A_missing_alias_or_member_is_reported_on_the_part_that_is_wrong(string text, string code, string fragment, string spanned)
    {
        string script = LanguageFeatureFixture.Import + text;
        Diagnostic diagnostic = await features.Single(script, code, fragment);
        Assert.Equal(spanned, LanguageFeatureFixture.Spanned(script, diagnostic));
    }

    [Fact]
    public async Task A_suggestion_fixes_only_the_wrong_part()
    {
        string script = LanguageFeatureFixture.Import + "window Main\n  Kit.Crad(\"a\")\n";
        Diagnostic diagnostic = await features.Single(script, "E0201", "Crad");
        TextEdit edit = Assert.Single(Assert.Single(diagnostic.Fixes).Edits);
        Assert.Equal(("Crad", "Card"), (script[edit.Span.Start.Offset..edit.Span.End.Offset], edit.NewText));
    }

    [Theory]
    [InlineData("window Main\n  Kit.Card()\n", "E0206", "missing the argument 'title'")]
    [InlineData("window Main\n  Kit.Card(\"a\", \"b\")\n", "E0206", "takes at most 1 argument")]
    [InlineData("window Main\n  Kit.Card(titel: \"a\")\n", "E0206", "has no parameter 'titel'")]
    [InlineData("window Main\n  Kit.Card(5)\n", "E0301", "expected String, found Integer")]
    [InlineData("window Main\n  Kit.Badge(\"a\") => Print(1)\n    Colour: #fff\n", "E0204", "unknown property 'Colour'")]
    public async Task Arguments_of_qualified_components_are_checked_like_unqualified_ones(string text, string code, string fragment)
    {
        IReadOnlyList<Diagnostic> diagnostics = await features.Fixture.Diagnostics(LanguageFeatureFixture.Import + text);
        Assert.Contains(diagnostics, diagnostic => diagnostic.Code == code && diagnostic.Message.Contains(fragment, StringComparison.Ordinal));
    }

    [Fact]
    public async Task An_unresolved_import_is_reported_once()
        => await features.Single("import \"Missing.ctrl\" as Gone\nwindow Main\n  Gone.Card(\"a\")\n    slot Header\n      Text \"h\"\nstyle S extends Gone.Base\n", "E0401", "Missing.ctrl");

    [Fact]
    public async Task A_component_usage_is_named_after_its_label_and_the_last_part_of_its_name()
    {
        AnalysisResult result = await features.Fixture.Analyze(LanguageFeatureFixture.Import + "import Badge from \"Kit.ctrl\"\nwindow Main\n  Kit.Card(\"Disks\")\n    Button \"Add\"\n  Kit.Card(title: \"Disks\")\n  Badge \"New mail\"\n  Kit.Badge(\"{1}\")\n");
        Assert.Empty(result.Diagnostics);
        Assert.Equal(["AddButton", "DisksCard", "DisksCard2", "NewMailBadge"], result.Entry.TopLevel["Main"].Members.Values.Where(member => member.Kind == SymbolKind.Node).Select(member => member.Name).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task A_local_component_declared_later_names_its_usages()
    {
        await features.Clean("window Main\n  Panel \"Disks\"\n  Button \"Go\" => Print(DisksPanel)\n\ncomponent Panel(title: String)\n  Text title\n");
        await features.Clean("function Look() => Main.DisksPanel\nwindow Main\n  Panel \"Disks\"\n\ncomponent Panel(title: String)\n  Text title\n");
    }

    [Fact]
    public async Task A_widget_given_its_primary_property_by_name_is_named_too()
        => await features.Clean("window Main\n  Button(Label: \"Add\")\n  Button \"Go\" => Print(AddButton)\n");

    [Fact]
    public async Task An_automatic_component_node_name_collides_like_any_other()
        => await features.Single(LanguageFeatureFixture.Import + "function DisksCard() => 1\nwindow Main\n  Kit.Card(\"Disks\")\n", "E0406", "DisksCard");

    [Fact]
    public async Task A_style_request_binds_no_names_and_needs_the_module()
    {
        await features.Clean("import styles from \"Kit.ctrl\"\nfunction Pick() => 1\n");
        await features.Single("import styles from \"Kit.ctrl\"\nfunction Main()\n  Print(styles)\n", "E0201", "unknown name 'styles'");
        await features.Single("import styles from \"Kit.ctrl\"\nfunction Main(value: Shade)\n  Print(value)\n", "E0201", "unknown type 'Shade'");
        await features.Single("import styles from \"Nope.ctrl\"\n", "E0401", "Nope.ctrl");
    }

    [Fact]
    public async Task A_style_request_checks_the_module_it_loads()
    {
        features.Fixture.Source.Add("/app/Look.ctrl", "style for Button\n  Colour: #000000\n");
        IReadOnlyList<Diagnostic> diagnostics = await features.Fixture.Diagnostics("import styles from \"Look\"\n");
        Assert.Equal("/app/Look.ctrl", Assert.Single(diagnostics).Span.File);
    }
}
