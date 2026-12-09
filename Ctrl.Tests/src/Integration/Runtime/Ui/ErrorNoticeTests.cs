namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Slow")]
public sealed class ErrorNoticeTests
{
    private readonly string script = """
        state log = []

        function Fail()
          throw "boom"

        function FailOther()
          throw "other"

        window MainWindow
          Column
            Button "Bad" => Fail()
            Button "Worse" => FailOther()
            Button "Good" => log.Add("good")
        """;

    private string? MessageText(UiHarness harness)
        => harness.WindowInstance().Notices.Bar.Descendants().First(node => node.Name == "NoticeMessage").Text;

    private string[] Log(UiHarness harness)
        => [.. ((ListValue)harness.State("log")).Items.Select(item => item.ToText())];

    [Fact]
    public async Task FailingHandlerShowsADismissibleNoticeOnItsWindow()
    {
        await using UiHarness harness = await UiHarness.Script(script);

        await harness.Click("BadButton");

        UiNotice notice = Assert.Single(harness.WindowInstance().Notices.Active);
        Assert.Contains("boom", notice.Message, StringComparison.Ordinal);
        string outline = await harness.Outline();
        Assert.Contains("NoticeMessage", outline, StringComparison.Ordinal);
        Assert.Contains("DismissNotice", outline, StringComparison.Ordinal);
        Assert.Contains("boom", MessageText(harness), StringComparison.Ordinal);
        Assert.Same(harness.WindowInstance().Notices.Bar, harness.WindowInstance().Root.Children[^1]);
    }

    [Fact]
    public async Task ClickingDismissRemovesTheNotice()
    {
        await using UiHarness harness = await UiHarness.Script(script);
        await harness.Click("BadButton");

        await harness.Click("DismissNotice");

        Assert.Empty(harness.WindowInstance().Notices.Active);
        string outline = await harness.Outline();
        Assert.DoesNotContain("DismissNotice", outline, StringComparison.Ordinal);
        Assert.DoesNotContain(harness.WindowInstance().Notices.Bar, harness.WindowInstance().Root.Children);
    }

    [Fact]
    public async Task WindowWithoutErrorsHasNoNoticeBar()
    {
        await using UiHarness harness = await UiHarness.Script(script);

        await harness.Click("GoodButton");

        Assert.Empty(harness.WindowInstance().Notices.Active);
        Assert.DoesNotContain(harness.WindowInstance().Notices.Bar, harness.WindowInstance().Root.Children);
        Assert.DoesNotContain("DismissNotice", await harness.Outline(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task SameFailureRepeatedOnlyRaisesTheCountOfOneNotice()
    {
        await using UiHarness harness = await UiHarness.Script(script);

        await harness.Click("BadButton");
        await harness.Click("BadButton");

        UiNotice notice = Assert.Single(harness.WindowInstance().Notices.Active);
        Assert.Equal(2, notice.Count);
        Assert.Contains("x2", MessageText(harness), StringComparison.Ordinal);
    }

    [Fact]
    public async Task DifferentFailuresGetTheirOwnNoticesAndDismissingOneKeepsTheOther()
    {
        await using UiHarness harness = await UiHarness.Script(script);
        await harness.Click("BadButton");
        await harness.Click("WorseButton");
        Assert.Equal(2, harness.WindowInstance().Notices.Active.Count);

        await harness.Click("DismissNotice");

        UiNotice remaining = Assert.Single(harness.WindowInstance().Notices.Active);
        Assert.Contains("other", remaining.Message, StringComparison.Ordinal);
        Assert.Contains(harness.WindowInstance().Notices.Bar, harness.WindowInstance().Root.Children);
    }

    [Fact]
    public async Task ErrorIsStillLoggedAndOtherHandlersStillWork()
    {
        await using UiHarness harness = await UiHarness.Script(script);

        await harness.Click("BadButton");
        await harness.Click("GoodButton");

        Assert.Contains(harness.Failures, failure => failure.Error.Message.Contains("boom", StringComparison.Ordinal));
        Assert.Contains(harness.WindowInstance().Errors, error => error.Message.Contains("boom", StringComparison.Ordinal));
        Assert.Contains("good", Log(harness));
    }

    [Fact]
    public async Task NoticeAppearsOnlyOnTheWindowThatOwnsTheHandler()
    {
        await using UiHarness harness = await UiHarness.Script("""
            function Fail()
              throw "boom"

            window First
              Column
                Button "Bad" => Fail()

            window Second
              Column
                Button "Fine"
            """);
        IWindowInstance first = harness.WindowInstance(0);
        IWindowInstance second = harness.WindowInstance(1);

        await harness.Click("BadButton", 0);

        Assert.Single(first.Notices.Active);
        Assert.Empty(second.Notices.Active);
    }

    [Fact]
    public async Task NoticeBarIsRenderedWithTheWindow()
    {
        await using UiHarness harness = await UiHarness.Script(script);
        await harness.Click("BadButton");

        ReadOnlyMemory<byte> picture = await harness.Screenshot();

        Assert.True(picture.Length > 0);
        Assert.True(harness.WindowInstance().Notices.Bar.Bounds.Height > 0);
    }

    [Fact]
    public async Task BindingErrorOfTheWindowRootShowsANoticeBecauseTheRootCannotBeReplaced()
    {
        await using UiHarness harness = await UiHarness.Script("""
            state broken = false

            function Check(flag)
              if flag
                throw "bad title"
              "fine"

            function Break()
              broken = true

            window MainWindow
              Title: Check(broken)
              Column
                Text "x"
            """);

        await harness.Call("Break");

        UiNotice notice = Assert.Single(harness.WindowInstance().Notices.Active);
        Assert.Contains("bad title", notice.Message, StringComparison.Ordinal);
        Assert.Equal("Column", harness.WindowInstance().Root.Children[0].Kind.ToString());
    }
}
