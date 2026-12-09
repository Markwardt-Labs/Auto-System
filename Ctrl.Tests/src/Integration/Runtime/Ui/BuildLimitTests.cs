namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Slow")]
public sealed class BuildLimitTests
{
    private readonly UiHarnessOptions small = new() { Limits = new() { MaximumComponentDepth = 20, MaximumElements = 200 } };

    private async Task<string> StartFailure(string script)
    {
        try
        {
            await using UiHarness harness = await UiHarness.Script(script, small);
            return string.Join('\n', harness.Failures.Select(failure => failure.Error.Message).Concat(harness.Runtime.Windows.Registry.Windows.SelectMany(window => window.Errors).Select(error => error.ToString())));
        }
        catch (ScriptException exception)
        {
            return exception.Message;
        }
    }

    [Theory]
    [InlineData("component Loop(n: Integer)\n  Column\n    Loop(n + 1)\n\nwindow MainWindow\n  Loop(0)\n")]
    [InlineData("component Box()\n  Column\n    slot\n\ncomponent Loop()\n  Box\n    Loop\n      slot\n\nwindow MainWindow\n  Loop\n")]
    [InlineData("component Ping()\n  Pong\n    slot\n\ncomponent Pong()\n  Ping\n    slot\n\nwindow MainWindow\n  Ping\n    Text \"x\"\n")]
    public async Task AComponentThatContainsItselfStopsAtTheNestingLimit(string script)
        => Assert.Contains("nested more than 20 deep", await StartFailure(script));

    [Fact]
    public async Task RecursionThatBranchesEndsTheBuildOnceWithOneError()
    {
        string failure = await StartFailure("component Tree()\n  Column\n    Tree\n    Tree\n\nwindow MainWindow\n  Tree\n");

        Assert.Single(failure.Split('\n'), line => line.Contains("nested more than 20 deep", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("component Tree(depth: Integer)\n  Column\n    if depth >= 0\n      Tree(depth + 1)\n      Tree(depth + 1)\n\nwindow MainWindow\n  Tree(0)\n")]
    [InlineData("component Tree(depth: Integer)\n  Column\n    for side in 0..2\n      Tree(depth + 1)\n\nwindow MainWindow\n  Tree(0)\n")]
    [InlineData("component Tree(depth: Integer)\n  Column\n    match depth\n      -1 => Text \"never\"\n      _ =>\n        Tree(depth + 1)\n        Tree(depth + 1)\n\nwindow MainWindow\n  Tree(0)\n")]
    public async Task BranchingRecursionInsideStructuresReportsALimitOnce(string script)
    {
        string failure = await StartFailure(script);

        Assert.Single(failure.Split('\n'), line => line.Contains("nested more than 20 deep", StringComparison.Ordinal) || line.Contains("more than 200 widgets", StringComparison.Ordinal));
    }

    [Fact]
    public async Task AListThatWouldExceedTheElementLimitStopsThere()
        => Assert.Contains("more than 200 widgets and components", await StartFailure("window MainWindow\n  Column\n    for row in 0..10000000\n      Text \"row {row}\"\n"));

    [Fact]
    public async Task RecursionThatEndsBuildsNormally()
    {
        await using UiHarness harness = await UiHarness.Script("""
            component Node(depth: Integer)
              Column
                Text "level {depth}"
                if depth < 5
                  Node(depth + 1)

            window MainWindow
              Node(0)
            """, small);

        Assert.Empty(harness.Failures);
        Assert.Contains("level 5", await harness.Outline());
    }

    [Fact]
    public async Task RemovedElementsReturnToTheBudget()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state shown = true

            component Rows()
              Column
                for row in 0..150
                  Text "row {row}"

            window MainWindow
              Column
                Button "Toggle" => shown = !shown
                if shown
                  Rows
            """, small);

        for (int round = 0; round < 6; round++)
        {
            await harness.Click("ToggleButton");
        }

        Assert.Empty(harness.Failures);
        Assert.Empty(harness.WindowInstance().Errors);
        Assert.Contains("row 149", await harness.Outline());
    }

    [Fact]
    public async Task GrowingPastTheLimitAfterTheWindowOpenedIsReportedAndTheInstanceSurvives()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state count = 3

            window MainWindow
              Column
                Button "Grow" => count = 1000000
                Button "Shrink" => count = 2
                for row in 0..count
                  Text "row {row}"
            """, small);

        await harness.Click("GrowButton");
        string reported = string.Join('\n', harness.Failures.Select(failure => failure.Error.Message).Concat(harness.WindowInstance().Errors.Select(error => error.ToString())));
        Assert.Contains("more than 200 widgets and components", reported);

        await harness.Click("ShrinkButton");
        Assert.Contains("row 1", await harness.Outline());
    }
}
