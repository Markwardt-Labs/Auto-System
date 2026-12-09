namespace Markwardt.ControlScript.Tests;

public sealed class WindowClosersTests
{
    private readonly Mock<IWindowInstance> window = new();

    [Fact]
    public async Task DeferredCloserForwardsToItsTarget()
    {
        Mock<IWindowCloser> target = new();
        target.Setup(mock => mock.Close(window.Object, It.IsAny<ScriptValue?>(), true, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        DeferredWindowCloser closer = new() { Target = target.Object };

        bool closed = await closer.Close(window.Object, new IntegerValue(1), true);

        Assert.True(closed);
        target.Verify(mock => mock.Close(window.Object, It.IsAny<ScriptValue?>(), true, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task DeferredCloserWithoutATargetThrows()
    {
        DeferredWindowCloser closer = new();

        await Assert.ThrowsAsync<InvalidOperationException>(async () => await closer.Close(window.Object, null));
    }

    [Fact]
    public async Task DeferredCloserPassesTheCancellationToken()
    {
        Mock<IWindowCloser> target = new();
        using CancellationTokenSource source = new();
        target.Setup(mock => mock.Close(window.Object, null, false, source.Token)).ReturnsAsync(false);
        DeferredWindowCloser closer = new() { Target = target.Object };

        Assert.False(await closer.Close(window.Object, null, false, source.Token));
    }

    [Fact]
    public void UiErrorIsAValueRecord()
        => Assert.Equal(new UiError { Source = "s", Message = "m" }, new UiError { Source = "s", Message = "m" });

    [Fact]
    public async Task InlineUiThreadRunsWorkAtOnceOnTheCallingThread()
    {
        InlineUiThread thread = new();
        int ran = 0;

        thread.Post(() => ran++);
        await thread.Invoke(() => ran++);
        int result = await thread.Invoke(() => ran++);

        Assert.Equal(3, ran);
        Assert.Equal(2, result);
        Assert.True(thread.IsUiThread);
    }
}
