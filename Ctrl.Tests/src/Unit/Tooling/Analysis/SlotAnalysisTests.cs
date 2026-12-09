namespace Markwardt.ControlScript.Tests;

public sealed class SlotAnalysisTests
{
    private readonly LanguageFeatureFixture features = new();

    private readonly string components = "component Page(title: String)\n  Column\n    Text title\n    slot Actions\n    slot\n    slot Footer\n\ncomponent Plain()\n  Row\n\ncomponent Bar()\n  Row\n    slot Items\n\n";

    [Theory]
    [InlineData("window Main\n  Page(\"a\")\n    slot Actions\n      Button \"Add\"\n    Text \"main\"\n    slot Footer\n      Text \"f\"\n")]
    [InlineData("window Main\n  Page(\"a\")\n")]
    [InlineData("window Main\n  Plain\n    Width: 3\n    on Click => Print(1)\n    let x = 1\n")]
    [InlineData("window Main\n  Bar\n    slot Items\n      Text \"a\"\n")]
    [InlineData("component Outer()\n  Page(\"a\")\n    slot Actions\n      slot Tools\n  Bar\n    slot Items\n      slot\n")]
    [InlineData("window Main\n  Page(\"a\")\n    slot Actions\n      Page(\"b\")\n        slot Footer\n          Text \"x\"\n")]
    [InlineData("window Main\n  Page(\"a\")\n    slot Actions\n      if true\n        Text \"x\"\n      for name in [\"a\"]\n        Text name\n")]
    public async Task Slots_are_filled_and_passed_on(string text)
        => await features.Clean(components + text);

    [Theory]
    [InlineData("component Twice()\n  Column\n    slot Header\n    slot Header\n", "the slot 'Header' is already declared")]
    [InlineData("component Twice()\n  Column\n    slot\n    slot\n", "the unnamed slot is already declared")]
    [InlineData("component Twice()\n  Column\n    slot\n    Page(\"a\")\n      slot Actions\n        slot\n", "already declared")]
    [InlineData("window Main\n  Page(\"a\")\n    slot Actions\n      Text \"1\"\n    slot Actions\n      Text \"2\"\n", "filled twice")]
    [InlineData("window Main\n  Page(\"a\")\n    slot Actoins\n      Text \"1\"\n", "did you mean 'Actions'?")]
    [InlineData("window Main\n  Plain\n    slot Header\n      Text \"1\"\n", "'Plain' has no slot 'Header'")]
    [InlineData("window Main\n  Column\n    slot Actions\n      Text \"1\"\n", "directly in the body of a component usage")]
    [InlineData("window Main\n  slot Actions\n    Text \"1\"\n", "directly in the body of a component usage")]
    [InlineData("component Other()\n  Column\n  slot Actions\n    Text \"1\"\n", "directly in the body of a component usage")]
    [InlineData("window Main\n  Page(\"a\")\n    if true\n      slot Actions\n        Text \"1\"\n", "directly in the body of a component usage")]
    [InlineData("window Main\n  Page(\"a\")\n    slot Actions\n      slot Footer\n        Text \"1\"\n", "directly in the body of a component usage")]
    [InlineData("window Main\n  Page(\"a\")\n    slot\n      Text \"1\"\n", "a bare 'slot' cannot have a block")]
    [InlineData("window Main\n  Column\n    slot\n      Text \"1\"\n", "a bare 'slot' cannot have a block")]
    [InlineData("window Main\n  Plain\n    Text \"1\"\n    Text \"2\"\n", "'Plain' has no unnamed slot")]
    [InlineData("window Main\n  Bar\n    if true\n      Text \"1\"\n", "'Bar' has no unnamed slot")]
    [InlineData("window Main\n  Bar\n    for name in [\"a\"]\n      Text name\n", "'Bar' has no unnamed slot")]
    [InlineData("component Outer()\n  Bar\n    slot\n", "'Bar' has no unnamed slot")]
    [InlineData("window Main\n  slot\n", "can only be written in a component")]
    [InlineData("window Main\n  Page(\"a\")\n    slot Actions\n      slot Mine\n", "can only be written in a component")]
    [InlineData("window Main\n  Page(\"a\")\n    slot Actions\n      Width: 3\n", "the block of a slot holds nodes")]
    public async Task Every_wrong_use_of_a_slot_is_reported(string text, string fragment)
        => await features.Single(components + text, "E0421", fragment);

    [Theory]
    [InlineData("window Main\n  Kit.Card(\"a\")\n    slot Headr\n      Text \"1\"\n", "'Kit.Card' has no slot 'Headr' | did you mean 'Header'?")]
    [InlineData("window Main\n  Kit.Badge(\"a\")\n    Text \"1\"\n", "'Kit.Badge' has no unnamed slot")]
    public async Task Slots_of_qualified_components_are_checked(string text, string fragment)
        => await features.Single(LanguageFeatureFixture.Import + text, "E0421", fragment);

    [Fact]
    public async Task Slots_of_imported_components_are_checked()
        => await features.Single("import Badge from \"Kit.ctrl\"\nwindow Main\n  Badge(\"a\")\n    Text \"1\"\n", "E0421", "has no unnamed slot");

    [Fact]
    public async Task Slot_content_is_analyzed_in_the_scope_of_the_caller()
    {
        await features.Clean(components + "window Main\n  state count = 0\n  Page(\"a\")\n    slot Actions\n      Button \"Add\" => count += 1\n  Button \"b\" => AddButton.Focus()\n");
        await features.Single(components + "window Main\n  Page(\"a\")\n    slot Actions\n      Text title\n", "E0201", "unknown name 'title'");
        await features.Single(components + "window Main\n  Page(\"a\")\n    slot Footer\n      Txet \"x\"\n", "E0201", "did you mean 'Text'?");
    }

    [Fact]
    public async Task A_part_block_in_a_usage_is_not_content()
        => await features.Clean("component Level()\n  Slider\n\nwindow Main\n  Level\n    Track\n      Height: 2\n");

    [Fact]
    public async Task A_slot_name_is_PascalCase()
        => await features.Single("component C()\n  Row\n    slot header\n", "W0101", "'header' names a slot");
}
