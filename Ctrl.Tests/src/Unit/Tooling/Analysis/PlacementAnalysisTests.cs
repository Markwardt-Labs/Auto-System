namespace Markwardt.ControlScript.Tests;

public sealed class PlacementAnalysisTests
{
    private readonly LanguageFeatureFixture features = new();

    private readonly string components = "component Card()\n  Column\n    slot\n\n";

    [Theory]
    [InlineData("window Main\n  state on1 = true\n  Column\n    if on1\n      Enabled: false\n", "the property 'Enabled'")]
    [InlineData("window Main\n  state on1 = true\n  Column\n    if on1\n      Text \"a\"\n    else\n      on Click => Print(1)\n", "the handler 'on Click'")]
    [InlineData("window Main\n  Column\n    for name in [\"a\"]\n      Hover\n        Background: #fff\n", "the 'Hover' state block")]
    [InlineData("window Main\n  state text1 = \"\"\n  Column\n    match text1\n      _ =>\n        Value <=> text1\n", "the binding of 'Value'")]
    [InlineData("window Main\n  Column\n    if true\n      style for Text\n        Color: #fff\n", "an unnamed style")]
    [InlineData("window Main\n  Slider\n    if true\n      Track\n        Background: #fff\n", "the part block 'Track'")]
    [InlineData("component Panel()\n  Width: 3\n  Column\n", "the body of a component is not one")]
    [InlineData("component Panel()\n  on Click => Print(1)\n  Column\n", "the handler 'on Click'")]
    [InlineData("component Panel()\n  Hover\n    Background: #fff\n  Column\n", "the 'Hover' state block")]
    [InlineData("window Main\n  ListView\n    Items: [1]\n    ItemHeight: 20\n    item(value)\n      on Click => Print(1)\n      Text \"a\"\n", "a template holds only the nodes")]
    [InlineData("window Main\n  ListView\n    Items: [1]\n    ItemHeight: 20\n    item(value)\n      Enabled: false\n", "the property 'Enabled'")]
    [InlineData("window Main\n  TableView\n    Items: [1]\n    TableColumn \"A\"\n      cell(value)\n        Hover\n          Background: #fff\n", "the 'Hover' state block")]
    [InlineData("window Main\n  Column\n    item(value)\n      Text \"a\"\n", "'item' makes the rows of a ListView")]
    [InlineData("window Main\n  ListView\n    Items: [1]\n    ItemHeight: 20\n    cell(value)\n      Text \"a\"\n", "'cell' makes the cells of a TableColumn")]
    [InlineData("window Main\n  item(value)\n    Text \"a\"\n", "'item' makes the rows of a ListView")]
    [InlineData("window Main\n  ListView\n    Items: [1]\n    ItemHeight: 20\n    if true\n      item(value)\n        Text \"a\"\n", "'item' makes the rows of a ListView")]
    [InlineData("window Main\n  Card\n    item(value)\n      Text \"a\"\n", "'item' makes the rows of a ListView")]
    [InlineData("window Main\n  ListView\n    Items: [1]\n    ItemHeight: 20\n    item(value)\n      Text \"a\"\n    item(value)\n      Text \"b\"\n", "already has an 'item' template")]
    [InlineData("tray Status\n  Button \"x\"\n", "a tray menu is built from MenuItem")]
    [InlineData("tray Status\n  if true\n    Tooltip: \"x\"\n", "the property 'Tooltip'")]
    [InlineData("tray Status\n  MenuItem \"x\"\n    shortcut Key.A => Print(1)\n", "this shortcut would never run")]
    [InlineData("tray Status\n  MenuItem \"x\"\n    on DoubleClick => Print(1)\n", "a tray menu runs only 'on Click'")]
    [InlineData("tray Status\n  MenuItem \"x\"\n    Background: #fff\n", "has only Label, Title, Checked")]
    public async Task A_line_that_would_be_ignored_is_reported(string text, string message)
    {
        AnalysisResult result = await features.Fixture.Analyze(components + text);

        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Code == "E0423" && diagnostic.Message.Contains(message, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("window Main\n  state on1 = true\n  Column\n    if on1\n      let x = 1\n      shortcut Key.A => Print(x)\n      Text \"a\"\n        Enabled: false\n")]
    [InlineData("component Panel()\n  shortcut Key.A => Print(1)\n  style for Text\n    Color: #fff\n  Text \"a\"\n  Text \"b\"\n")]
    [InlineData("window Main\n  ListView\n    Items: [1]\n    ItemHeight: 20\n    item(value)\n      style for Text\n        Color: #fff\n      Row\n        Text \"{value}\"\n")]
    [InlineData("state items = [1]\n\ntray Status\n  let prefix = \"n\"\n  for value in items\n    MenuItem \"{prefix}{value}\" => Print(value)\n  if items.Length > 0\n    Separator\n  match items.Length\n    _ => Menu \"More\"\n  on Click => Print(1)\n")]
    public async Task Lines_that_apply_are_accepted(string text)
        => await features.Clean(components + text);
}
