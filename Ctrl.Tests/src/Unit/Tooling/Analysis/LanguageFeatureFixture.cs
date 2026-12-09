namespace Markwardt.ControlScript.Tests;

/// <summary>
/// A tooling fixture with a library module <c>/app/Kit.ctrl</c> of components, styles, themes, windows and types, and assertions on single diagnostics.
/// </summary>
internal sealed class LanguageFeatureFixture
{
    public static readonly string Import = "import \"Kit.ctrl\" as Kit\n";

    public static readonly string Library = """
        component Card(title: String)
          Column
            Text title
            slot Header
            slot

        component Badge(label: String)
          Text label

        private component Secret()
          Row

        style Rounded
          CornerRadius: 8

        style Primary for Button extends Rounded
          Color: #ffffff

        style Wide for Badge
          Padding: 2

        style Tracked
          Track
            Height: 4

        private style Hidden
          Padding: 1

        theme Ocean extends Dark
          Accent: #06b6d4

        enumeration Shade
          Dark
          Light

        record Item
          Name: String

        window Confirm(message: String, count: Integer = 0) hidden
          Text message

        function Pick(choose: Function(Shade) -> Boolean) => choose(.Dark)
        """ + "\n";

    public LanguageFeatureFixture()
        => Fixture.Source.Add("/app/Kit.ctrl", Library);

    public ToolingFixture Fixture { get; } = new();

    public async Task Clean(string text)
    {
        IReadOnlyList<Diagnostic> diagnostics = await Fixture.Diagnostics(text);
        Assert.True(diagnostics.Count == 0, string.Join("\n", diagnostics.Select(diagnostic => $"{diagnostic.Span.File}:{diagnostic.Span.Line} {diagnostic.Code} {diagnostic.Message}")));
    }

    public async Task<Diagnostic> Single(string text, string code, string fragment)
    {
        IReadOnlyList<Diagnostic> diagnostics = await Fixture.Diagnostics(text);
        Assert.True(diagnostics.Count == 1, $"expected one {code}, got:\n" + string.Join("\n", diagnostics.Select(diagnostic => $"{diagnostic.Span.File}:{diagnostic.Span.Line} {diagnostic.Code} {diagnostic.Message}")));
        Diagnostic found = diagnostics[0];
        Assert.Equal(code, found.Code);
        Assert.Contains(fragment, $"{found.Message} | {found.Hint}");
        return found;
    }

    public static string Spanned(string text, Diagnostic diagnostic)
        => text[diagnostic.Span.Start.Offset..diagnostic.Span.End.Offset];
}
