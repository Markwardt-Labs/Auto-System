namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Slow")]
public sealed class NotesExampleTests
{
    private async Task<UiHarness> Start(Mock<IPlatformDialogs> dialogs)
        => await UiHarness.Example("Notes.ctrl", new UiHarnessOptions { UseHost = true, Dialogs = dialogs.Object });

    [Fact]
    public async Task StartsUntitledAndEmpty()
    {
        await using UiHarness harness = await Start(new Mock<IPlatformDialogs>());

        Assert.Equal("Untitled", harness.Window().Title);
        Assert.Equal(string.Empty, harness.Node("Editor").Properties.Get("Value", "x"));
        Assert.Empty(harness.Failures);
    }

    [Fact]
    public async Task TypingMarksTheDocumentModifiedInTheTitle()
    {
        await using UiHarness harness = await Start(new Mock<IPlatformDialogs>());

        await harness.Type("Editor", "hello");

        Assert.Equal("hello", ((StringValue)harness.State("content")).Text);
        Assert.True(((BooleanValue)harness.State("modified")).Value);
        Assert.Equal("Untitled *", harness.Window().Title);
    }

    [Fact]
    public async Task ControlOLoadsTheChosenFileThroughTheDialogAndFileSystem()
    {
        Mock<IPlatformDialogs> dialogs = new();
        await using UiHarness harness = await Start(dialogs);
        string path = Path.Combine(harness.Host.Work, "todo.txt");
        File.WriteAllText(path, "milk\neggs");
        dialogs.Setup(mock => mock.OpenFiles(It.IsAny<FileDialogOptions>(), It.IsAny<CancellationToken>())).ReturnsAsync([path]);

        await harness.Press(Key.O, ModifierKey.Control);

        Assert.Equal("milk\neggs", harness.Node("Editor").Properties.Get("Value", string.Empty));
        Assert.Equal("todo.txt", harness.Window().Title);
        Assert.False(((BooleanValue)harness.State("modified")).Value);
    }

    [Fact]
    public async Task CancellingTheOpenDialogChangesNothing()
    {
        Mock<IPlatformDialogs> dialogs = new();
        dialogs.Setup(mock => mock.OpenFiles(It.IsAny<FileDialogOptions>(), It.IsAny<CancellationToken>())).ReturnsAsync((IReadOnlyList<string>?)null);
        await using UiHarness harness = await Start(dialogs);

        await harness.Press(Key.O, ModifierKey.Control);

        Assert.Equal("Untitled", harness.Window().Title);
    }

    [Fact]
    public async Task OpenMenuItemDoesTheSameAsTheShortcut()
    {
        Mock<IPlatformDialogs> dialogs = new();
        await using UiHarness harness = await Start(dialogs);
        string path = Path.Combine(harness.Host.Work, "menu.txt");
        File.WriteAllText(path, "from menu");
        dialogs.Setup(mock => mock.OpenFiles(It.IsAny<FileDialogOptions>(), It.IsAny<CancellationToken>())).ReturnsAsync([path]);

        await harness.Click("File");
        await harness.Click("OpenMenuItem");

        Assert.Equal("from menu", ((StringValue)harness.State("content")).Text);
    }

    [Fact]
    public async Task ControlSSavesToTheChosenPathAndClearsTheModifiedMark()
    {
        Mock<IPlatformDialogs> dialogs = new();
        await using UiHarness harness = await Start(dialogs);
        string path = Path.Combine(harness.Host.Work, "out.txt");
        dialogs.Setup(mock => mock.SaveFile(It.IsAny<FileDialogOptions>(), It.IsAny<CancellationToken>())).ReturnsAsync(path);

        await harness.Type("Editor", "saved text");
        await harness.Press(Key.S, ModifierKey.Control);

        Assert.True(await harness.Runtime.Inspector.WaitFor(() => File.Exists(path) && File.ReadAllText(path) == "saved text"));
        Assert.Equal("out.txt", harness.Window().Title);
        dialogs.Verify(mock => mock.SaveFile(It.Is<FileDialogOptions>(options => options.FileName == "Notes.txt"), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task SavingAgainReusesThePathWithoutAskingAgain()
    {
        Mock<IPlatformDialogs> dialogs = new();
        await using UiHarness harness = await Start(dialogs);
        string path = Path.Combine(harness.Host.Work, "again.txt");
        dialogs.Setup(mock => mock.SaveFile(It.IsAny<FileDialogOptions>(), It.IsAny<CancellationToken>())).ReturnsAsync(path);

        await harness.Type("Editor", "one");
        await harness.Press(Key.S, ModifierKey.Control);
        await harness.Type("Editor", "two");
        await harness.Press(Key.S, ModifierKey.Control);

        Assert.True(await harness.Runtime.Inspector.WaitFor(() => File.ReadAllText(path) == "two"));
        dialogs.Verify(mock => mock.SaveFile(It.IsAny<FileDialogOptions>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ClosingAModifiedDocumentAsksAndNoKeepsTheWindow()
    {
        Mock<IPlatformDialogs> dialogs = new();
        dialogs.Setup(mock => mock.ShowMessage(It.IsAny<MessageDialogOptions>(), It.IsAny<CancellationToken>())).ReturnsAsync(DialogButton.No);
        await using UiHarness harness = await Start(dialogs);

        await harness.Type("Editor", "unsaved");
        await harness.Inject(0, window => window.InjectCloseRequest());
        await harness.Settle();

        Assert.Single(harness.Runtime.Windows.Registry.Windows);
        dialogs.Verify(mock => mock.ShowMessage(It.Is<MessageDialogOptions>(options => options.Title == "Unsaved changes" && options.Text == "Discard your changes?"), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ClosingAModifiedDocumentAndConfirmingClosesTheWindow()
    {
        Mock<IPlatformDialogs> dialogs = new();
        dialogs.Setup(mock => mock.ShowMessage(It.IsAny<MessageDialogOptions>(), It.IsAny<CancellationToken>())).ReturnsAsync(DialogButton.Yes);
        await using UiHarness harness = await Start(dialogs);

        await harness.Type("Editor", "unsaved");
        await harness.Inject(0, window => window.InjectCloseRequest());
        await harness.Runtime.Inspector.WaitFor(() => harness.Runtime.Windows.Registry.Windows.Count == 0);

        Assert.Empty(harness.Runtime.Windows.Registry.Windows);
    }

    [Fact]
    public async Task ClosingAnUnmodifiedDocumentDoesNotAsk()
    {
        Mock<IPlatformDialogs> dialogs = new();
        await using UiHarness harness = await Start(dialogs);

        await harness.Inject(0, window => window.InjectCloseRequest());
        await harness.Runtime.Inspector.WaitFor(() => harness.Runtime.Windows.Registry.Windows.Count == 0);

        dialogs.Verify(mock => mock.ShowMessage(It.IsAny<MessageDialogOptions>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task SaveMenuItemIsEnabledOnlyWhenThereIsSomethingToSave()
    {
        Mock<IPlatformDialogs> dialogs = new();
        await using UiHarness harness = await Start(dialogs);
        string path = Path.Combine(harness.Host.Work, "enabled.txt");
        File.WriteAllText(path, "x");
        dialogs.Setup(mock => mock.OpenFiles(It.IsAny<FileDialogOptions>(), It.IsAny<CancellationToken>())).ReturnsAsync([path]);

        Assert.True(harness.Node("SaveMenuItem").Enabled);
        await harness.Press(Key.O, ModifierKey.Control);
        Assert.False(harness.Node("SaveMenuItem").Enabled);
        await harness.Type("Editor", "changed");
        Assert.True(harness.Node("SaveMenuItem").Enabled);
    }

    [Fact]
    public async Task ReadingAFileWithoutTheReadFilesPermissionFailsTheHandler()
    {
        Mock<IPlatformDialogs> dialogs = new();
        string path = Path.Combine(Path.GetTempPath(), "ctrl-notes-" + Guid.NewGuid().ToString("N") + ".txt");
        File.WriteAllText(path, "secret");
        try
        {
            dialogs.Setup(mock => mock.OpenFiles(It.IsAny<FileDialogOptions>(), It.IsAny<CancellationToken>())).ReturnsAsync([path]);
            await using UiHarness harness = await UiHarness.Example("Notes.ctrl", new UiHarnessOptions { Dialogs = dialogs.Object, Grant = new PermissionGrant { Permissions = new HashSet<string>(), ApplicationName = "Notes" } });

            await harness.Press(Key.O, ModifierKey.Control);

            Assert.Equal(string.Empty, ((StringValue)harness.State("content")).Text);
            Assert.NotEmpty(harness.Failures);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task QuitMenuItemClosesTheWindow()
    {
        await using UiHarness harness = await Start(new Mock<IPlatformDialogs>());

        await harness.Click("File");
        await harness.Click("QuitMenuItem");

        Assert.Empty(harness.Runtime.Windows.Registry.Windows);
    }
}
