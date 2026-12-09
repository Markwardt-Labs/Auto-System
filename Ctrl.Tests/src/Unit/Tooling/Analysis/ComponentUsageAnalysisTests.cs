namespace Markwardt.ControlScript.Tests;

public sealed class ComponentUsageAnalysisTests
{
    private readonly LanguageFeatureFixture features = new();

    private readonly string declarations = """
        component Level(label: String)
          Slider
            Value: 1

        component Wrapped(label: String)
          Level(label)

        component Pair(label: String)
          Text label
          Text label

        component Maybe(label: String)
          if label != ""
            Text label

        component Rows(entries: List<String>)
          Column
            for entry in entries
              Button "Remove"
        """ + "\n";

    [Theory]
    [InlineData("window W\n  Level(\"a\")\n    Track\n      Height: 4\n    Thumb\n      Hover\n        Opacity: 0.5\n    Hover\n      Opacity: 0.5\n")]
    [InlineData("window W\n  Wrapped(\"a\")\n    Fill\n      Opacity: 0.5\n    Value: 2\n")]
    [InlineData("window W\n  Maybe(\"a\")\n    Color: #ffffff\n")]
    [InlineData("window W\n  Rows([\"a\"])\n\nfunction F()\n  Automation.Click(W.RemoveButton[\"a\"])\n")]
    public async Task Lines_for_the_root_that_it_has_are_accepted(string text)
        => await features.Clean(declarations + text);

    [Theory]
    [InlineData("window W\n  Level(\"a\")\n    Trakc\n      Height: 4\n", "E0416", "Trakc")]
    [InlineData("window W\n  Wrapped(\"a\")\n    Arrow\n      Height: 4\n", "E0416", "Arrow")]
    [InlineData("window W\n  Pair(\"a\")\n    Width: 4\n", "E0204", "does not have a single root")]
    [InlineData("window W\n  Pair(\"a\")\n    Hover\n      Opacity: 0.5\n", "E0204", "does not have a single root")]
    [InlineData("window W\n  Pair(\"a\")\n    on Click => Print(1)\n", "E0204", "does not have a single root")]
    [InlineData("window W\n  Pair(\"a\") => Print(1)\n", "E0204", "does not have a single root")]
    [InlineData("window W\n  Pair(\"a\")\n    Track\n      Height: 4\n", "E0416", "does not have a single root")]
    public async Task Lines_the_root_cannot_take_are_reported(string text, string code, string fragment)
        => await features.Single(declarations + text, code, fragment);

    [Theory]
    [InlineData("Pair")]
    [InlineData("Maybe")]
    public async Task A_component_without_a_fixed_root_is_not_named_automatically(string component)
        => await features.Single(declarations + $"window W\n  {component}(\"Disks\")\n\nfunction F()\n  Print(W.Disks{component})\n", "E0204", $"Disks{component}");

    [Fact]
    public async Task Names_in_repeated_content_are_not_numbered()
        => await features.Single("window W\n  for entry in [\"a\"]\n    Button \"Add\"\n    Button \"Add\"\n\nfunction F()\n  Print(W.AddButton2)\n", "E0204", "AddButton2");
}
