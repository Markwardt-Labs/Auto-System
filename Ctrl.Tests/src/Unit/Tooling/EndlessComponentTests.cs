namespace Markwardt.ControlScript.Tests;

public sealed class EndlessComponentTests
{
    private readonly ToolingFixture fixture = new();

    [Theory]
    [InlineData("component Loop()\n  Column\n    Loop\n", "Loop -> Loop")]
    [InlineData("component Loop()\n  Loop\n", "Loop -> Loop")]
    [InlineData("component Ping()\n  Column\n    Pong\n\ncomponent Pong()\n  Row\n    Ping\n", "Ping -> Pong -> Ping")]
    [InlineData("component Tree()\n  Column\n    Tree\n    Tree\n", "Tree -> Tree")]
    public async Task AComponentThatAlwaysContainsItselfIsReportedOnce(string source, string route)
    {
        Diagnostic diagnostic = Assert.Single(await fixture.Diagnostics(source + "\nwindow MainWindow\n  Column\n"), item => item.Code == "E0422");

        Assert.Contains(route, diagnostic.Message);
    }

    [Theory]
    [InlineData("component Node(depth: Integer)\n  Column\n    if depth < 3\n      Node(depth + 1)\n")]
    [InlineData("component Node(children: List<Integer>)\n  Column\n    for child in children\n      Node([])\n")]
    [InlineData("component Node(depth: Integer)\n  Column\n    match depth\n      0 => Text \"done\"\n      _ => Node(depth - 1)\n")]
    [InlineData("component Box()\n  Column\n\ncomponent Node()\n  Box\n    Node\n")]
    [InlineData("component Leaf()\n  Text \"leaf\"\n\ncomponent Pair()\n  Column\n    Leaf\n    Leaf\n")]
    public async Task RecursionThatCanEndAndSharedComponentsAreAccepted(string source)
        => Assert.DoesNotContain("E0422", await fixture.Codes(source + "\nwindow MainWindow\n  Column\n"));
}
