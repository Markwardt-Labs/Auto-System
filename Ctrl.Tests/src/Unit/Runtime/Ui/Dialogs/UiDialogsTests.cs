namespace Markwardt.ControlScript.Tests;

public sealed class UiDialogsTests
{
    public UiDialogsTests()
    {
        platform.SetupGet(mock => mock.Dialogs).Returns(dialogs.Object);
        host.SetupGet(mock => mock.Platform).Returns(platform.Object);
        host.Setup(mock => mock.Invoke(It.IsAny<Func<Task<IReadOnlyList<string>?>>>(), It.IsAny<CancellationToken>())).Returns<Func<Task<IReadOnlyList<string>?>>, CancellationToken>((work, _) => ValueTask.FromResult(work()));
        host.Setup(mock => mock.Invoke(It.IsAny<Func<Task<string?>>>(), It.IsAny<CancellationToken>())).Returns<Func<Task<string?>>, CancellationToken>((work, _) => ValueTask.FromResult(work()));
        host.Setup(mock => mock.Invoke(It.IsAny<Func<Task<DialogButton>>>(), It.IsAny<CancellationToken>())).Returns<Func<Task<DialogButton>>, CancellationToken>((work, _) => ValueTask.FromResult(work()));
        Mock<IWindowSurface> surface = new();
        surface.SetupGet(mock => mock.Platform).Returns(parent.Object);
        Mock<IWindowInstance> current = new();
        current.SetupGet(mock => mock.Surface).Returns(surface.Object);
        registry.SetupGet(mock => mock.Current).Returns(current.Object);
    }

    private readonly Mock<IWindowHost> host = new();
    private readonly Mock<IPlatform> platform = new();
    private readonly Mock<IPlatformDialogs> dialogs = new();
    private readonly Mock<IWindowRegistry> registry = new();
    private readonly Mock<IPlatformWindow> parent = new();

    private UiDialogs Create()
        => new(host.Object, registry.Object, new TitleGuard());

    [Fact]
    public async Task OpenFilesPassesTheOptionsWithTheCurrentWindowAsParent()
    {
        dialogs.Setup(mock => mock.OpenFiles(It.IsAny<FileDialogOptions>(), It.IsAny<CancellationToken>())).ReturnsAsync(["/a"]);

        IReadOnlyList<string>? chosen = await Create().OpenFiles(new FileDialogOptions { Title = "Pick" });

        Assert.Equal(["/a"], chosen);
        dialogs.Verify(mock => mock.OpenFiles(It.Is<FileDialogOptions>(options => options.Title == "Pick" && ReferenceEquals(options.Parent, parent.Object)), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task SaveFileReturnsTheChosenPath()
    {
        dialogs.Setup(mock => mock.SaveFile(It.IsAny<FileDialogOptions>(), It.IsAny<CancellationToken>())).ReturnsAsync("/out");

        Assert.Equal("/out", await Create().SaveFile(new FileDialogOptions { FileName = "x" }));
    }

    [Fact]
    public async Task PickFolderReturnsNullWhenCancelled()
    {
        dialogs.Setup(mock => mock.PickFolder(It.IsAny<FileDialogOptions>(), It.IsAny<CancellationToken>())).ReturnsAsync((string?)null);

        Assert.Null(await Create().PickFolder(new FileDialogOptions()));
    }

    [Fact]
    public async Task ShowMessageReturnsThePressedButton()
    {
        dialogs.Setup(mock => mock.ShowMessage(It.IsAny<MessageDialogOptions>(), It.IsAny<CancellationToken>())).ReturnsAsync(DialogButton.Retry);

        Assert.Equal(DialogButton.Retry, await Create().ShowMessage(new MessageDialogOptions { Text = "t" }));
    }

    [Theory]
    [InlineData("ctrl")]
    [InlineData("CTRL")]
    [InlineData(" Ctrl ")]
    public async Task ShowMessageReplacesAConsTitle(string title)
    {
        dialogs.Setup(mock => mock.ShowMessage(It.IsAny<MessageDialogOptions>(), It.IsAny<CancellationToken>())).ReturnsAsync(DialogButton.Okay);

        await Create().ShowMessage(new MessageDialogOptions { Text = "t", Title = title });

        dialogs.Verify(mock => mock.ShowMessage(It.Is<MessageDialogOptions>(options => options.Title == "Message"), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ShowMessageKeepsAnOrdinaryTitleAndANullTitle()
    {
        dialogs.Setup(mock => mock.ShowMessage(It.IsAny<MessageDialogOptions>(), It.IsAny<CancellationToken>())).ReturnsAsync(DialogButton.Okay);
        UiDialogs subject = Create();

        await subject.ShowMessage(new MessageDialogOptions { Text = "t", Title = "Saved" });
        await subject.ShowMessage(new MessageDialogOptions { Text = "t" });

        dialogs.Verify(mock => mock.ShowMessage(It.Is<MessageDialogOptions>(options => options.Title == "Saved"), It.IsAny<CancellationToken>()), Times.Once);
        dialogs.Verify(mock => mock.ShowMessage(It.Is<MessageDialogOptions>(options => options.Title == null), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task DialogsHaveNoParentWhenNoWindowIsOpen()
    {
        registry.SetupGet(mock => mock.Current).Returns((IWindowInstance?)null);
        dialogs.Setup(mock => mock.OpenFiles(It.IsAny<FileDialogOptions>(), It.IsAny<CancellationToken>())).ReturnsAsync((IReadOnlyList<string>?)null);

        await Create().OpenFiles(new FileDialogOptions());

        dialogs.Verify(mock => mock.OpenFiles(It.Is<FileDialogOptions>(options => options.Parent == null), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task PromptForwardsTheQuestionToTheHostWithTheParent()
    {
        host.Setup(mock => mock.Prompt(It.IsAny<PromptOptions>(), It.IsAny<CancellationToken>())).ReturnsAsync("Ada");

        string? answer = await Create().Prompt("Name?", "ctrl", "Grace");

        Assert.Equal("Ada", answer);
        host.Verify(mock => mock.Prompt(It.Is<PromptOptions>(options => options.Text == "Name?" && options.Title == "Message" && options.Initial == "Grace" && ReferenceEquals(options.Parent, parent.Object)), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task PromptReturnsNullWhenTheUserCancels()
    {
        host.Setup(mock => mock.Prompt(It.IsAny<PromptOptions>(), It.IsAny<CancellationToken>())).ReturnsAsync((string?)null);

        Assert.Null(await Create().Prompt("Name?", null, string.Empty));
    }
}
