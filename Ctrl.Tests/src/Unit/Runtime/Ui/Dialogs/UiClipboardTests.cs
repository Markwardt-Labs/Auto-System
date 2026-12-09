namespace Markwardt.ControlScript.Tests;

public sealed class UiClipboardTests
{
    public UiClipboardTests()
    {
        platform.SetupGet(mock => mock.Clipboard).Returns(clipboard.Object);
        host.SetupGet(mock => mock.Platform).Returns(platform.Object);
        host.Setup(mock => mock.Invoke(It.IsAny<Func<string>>(), It.IsAny<CancellationToken>())).Returns<Func<string>, CancellationToken>((work, _) => ValueTask.FromResult(work()));
        host.Setup(mock => mock.Invoke(It.IsAny<Action>(), It.IsAny<CancellationToken>())).Returns<Action, CancellationToken>((work, _) =>
        {
            work();
            return ValueTask.CompletedTask;
        });
    }

    private readonly Mock<IWindowHost> host = new();
    private readonly Mock<IPlatform> platform = new();
    private readonly Mock<IPlatformClipboard> clipboard = new();

    [Fact]
    public async Task ReadReturnsTheClipboardTextFromTheUiThread()
    {
        clipboard.Setup(mock => mock.Read()).Returns("pasted");
        UiClipboard subject = new(host.Object);

        Assert.Equal("pasted", await subject.Read());
        host.Verify(mock => mock.Invoke(It.IsAny<Func<string>>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task WriteSendsTheTextToThePlatformClipboard()
    {
        UiClipboard subject = new(host.Object);

        await subject.Write("copied");

        clipboard.Verify(mock => mock.Write("copied"), Times.Once);
    }

    [Fact]
    public async Task ClearEmptiesThePlatformClipboard()
    {
        UiClipboard subject = new(host.Object);

        await subject.Clear();

        clipboard.Verify(mock => mock.Clear(), Times.Once);
    }

    [Fact]
    public async Task WriteOfEmptyTextIsStillForwarded()
    {
        UiClipboard subject = new(host.Object);

        await subject.Write(string.Empty);

        clipboard.Verify(mock => mock.Write(string.Empty), Times.Once);
    }
}
