namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Slow")]
public sealed class DialogTests
{
    private string[] Log(UiHarness harness)
        => [.. ((ListValue)harness.State("log")).Items.Select(item => item.ToText())];

    private Mock<IPlatformDialogs> Dialogs()
        => new();

    private string Script(string handler)
        => $"state log = []\n\nwindow MainWindow\n  Column\n    Button \"Go\"\n      on Click\n{string.Join('\n', handler.Split('\n').Select(line => "        " + line))}\n";

    [Fact]
    public async Task OpenReturnsTheChosenPaths()
    {
        Mock<IPlatformDialogs> dialogs = Dialogs();
        dialogs.Setup(mock => mock.OpenFiles(It.IsAny<FileDialogOptions>(), It.IsAny<CancellationToken>())).ReturnsAsync(["/a.txt", "/b.txt"]);
        await using UiHarness harness = await UiHarness.Script(Script("constant paths = UserInterface.Dialog.Open(title: \"Pick\", allowMultiple: true)\nlog.Add(paths.Join(\",\"))"), new UiHarnessOptions { Dialogs = dialogs.Object });

        await harness.Click("GoButton");
        Assert.Equal(["/a.txt,/b.txt"], Log(harness));
        dialogs.Verify(mock => mock.OpenFiles(It.Is<FileDialogOptions>(options => options.Title == "Pick" && options.AllowMultiple), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task OpenReturnsNullWhenCancelled()
    {
        Mock<IPlatformDialogs> dialogs = Dialogs();
        dialogs.Setup(mock => mock.OpenFiles(It.IsAny<FileDialogOptions>(), It.IsAny<CancellationToken>())).ReturnsAsync((IReadOnlyList<string>?)null);
        await using UiHarness harness = await UiHarness.Script(Script("constant paths = UserInterface.Dialog.Open()\nlog.Add(\"{paths == null}\")"), new UiHarnessOptions { Dialogs = dialogs.Object });

        await harness.Click("GoButton");
        Assert.Equal(["true"], Log(harness));
    }

    [Fact]
    public async Task OpenPassesFiltersAndTheStartDirectory()
    {
        Mock<IPlatformDialogs> dialogs = Dialogs();
        FileDialogOptions? seen = null;
        dialogs.Setup(mock => mock.OpenFiles(It.IsAny<FileDialogOptions>(), It.IsAny<CancellationToken>())).Callback<FileDialogOptions, CancellationToken>((options, _) => seen = options).ReturnsAsync((IReadOnlyList<string>?)null);
        await using UiHarness harness = await UiHarness.Script(
            Script("UserInterface.Dialog.Open(filters: [FileFilter(\"Text\", [\"*.txt\", \"*.md\"])], startDirectory: \"/work\")"),
            new UiHarnessOptions { Dialogs = dialogs.Object });

        await harness.Click("GoButton");
        Assert.NotNull(seen);
        Assert.Equal("/work", seen!.StartDirectory);
        FileDialogFilter filter = Assert.Single(seen.Filters);
        Assert.Equal("Text", filter.Name);
        Assert.Equal(["*.txt", "*.md"], filter.Patterns);
    }

    [Fact]
    public async Task SaveReturnsOnePath()
    {
        Mock<IPlatformDialogs> dialogs = Dialogs();
        dialogs.Setup(mock => mock.SaveFile(It.IsAny<FileDialogOptions>(), It.IsAny<CancellationToken>())).ReturnsAsync("/out.txt");
        await using UiHarness harness = await UiHarness.Script(Script("log.Add(UserInterface.Dialog.Save(fileName: \"draft.txt\"))"), new UiHarnessOptions { Dialogs = dialogs.Object });

        await harness.Click("GoButton");
        Assert.Equal(["/out.txt"], Log(harness));
        dialogs.Verify(mock => mock.SaveFile(It.Is<FileDialogOptions>(options => options.FileName == "draft.txt"), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task FolderReturnsAFolder()
    {
        Mock<IPlatformDialogs> dialogs = Dialogs();
        dialogs.Setup(mock => mock.PickFolder(It.IsAny<FileDialogOptions>(), It.IsAny<CancellationToken>())).ReturnsAsync("/home/user");
        await using UiHarness harness = await UiHarness.Script(Script("log.Add(UserInterface.Dialog.Folder(title: \"Where\"))"), new UiHarnessOptions { Dialogs = dialogs.Object });

        await harness.Click("GoButton");
        Assert.Equal(["/home/user"], Log(harness));
    }

    [Fact]
    public async Task MessageReturnsThePressedButton()
    {
        Mock<IPlatformDialogs> dialogs = Dialogs();
        dialogs.Setup(mock => mock.ShowMessage(It.IsAny<MessageDialogOptions>(), It.IsAny<CancellationToken>())).ReturnsAsync(DialogButton.Discard);
        await using UiHarness harness = await UiHarness.Script(
            Script("constant pressed = UserInterface.Dialog.Message(\"Save changes?\", title: \"Unsaved\", buttons: [DialogButton.Save, DialogButton.Discard, DialogButton.Cancel])\nlog.Add(\"{pressed}\")"),
            new UiHarnessOptions { Dialogs = dialogs.Object });

        await harness.Click("GoButton");
        Assert.Equal(["Discard"], Log(harness));
        dialogs.Verify(mock => mock.ShowMessage(It.Is<MessageDialogOptions>(options => options.Text == "Save changes?" && options.Title == "Unsaved" && options.Buttons.SequenceEqual(new[] { DialogButton.Save, DialogButton.Discard, DialogButton.Cancel })), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task MessageDefaultsToAnOkayButton()
    {
        Mock<IPlatformDialogs> dialogs = Dialogs();
        dialogs.Setup(mock => mock.ShowMessage(It.IsAny<MessageDialogOptions>(), It.IsAny<CancellationToken>())).ReturnsAsync(DialogButton.Okay);
        await using UiHarness harness = await UiHarness.Script(Script("UserInterface.Dialog.Message(\"Hello\")"), new UiHarnessOptions { Dialogs = dialogs.Object });

        await harness.Click("GoButton");
        dialogs.Verify(mock => mock.ShowMessage(It.Is<MessageDialogOptions>(options => options.Buttons.SequenceEqual(new[] { DialogButton.Okay })), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Theory]
    [InlineData("Yes", "true")]
    [InlineData("Okay", "true")]
    [InlineData("No", "false")]
    [InlineData("Cancel", "false")]
    public async Task ConfirmIsTrueForTheAffirmativeAnswer(string pressed, string expected)
    {
        Mock<IPlatformDialogs> dialogs = Dialogs();
        dialogs.Setup(mock => mock.ShowMessage(It.IsAny<MessageDialogOptions>(), It.IsAny<CancellationToken>())).ReturnsAsync(Enum.Parse<DialogButton>(pressed));
        await using UiHarness harness = await UiHarness.Script(Script("log.Add(\"{UserInterface.Dialog.Confirm(\"Sure?\")}\")"), new UiHarnessOptions { Dialogs = dialogs.Object });

        await harness.Click("GoButton");
        Assert.Equal([expected], Log(harness));
    }

    [Fact]
    public async Task ErrorShowsAnErrorMessageWithAnAcknowledgement()
    {
        Mock<IPlatformDialogs> dialogs = Dialogs();
        dialogs.Setup(mock => mock.ShowMessage(It.IsAny<MessageDialogOptions>(), It.IsAny<CancellationToken>())).ReturnsAsync(DialogButton.Okay);
        await using UiHarness harness = await UiHarness.Script(Script("UserInterface.Dialog.Error(\"Disk full\", title: \"Oops\")\nlog.Add(\"after\")"), new UiHarnessOptions { Dialogs = dialogs.Object });

        await harness.Click("GoButton");
        Assert.Equal(["after"], Log(harness));
        dialogs.Verify(mock => mock.ShowMessage(It.Is<MessageDialogOptions>(options => options.IsError && options.Text == "Disk full" && options.Title == "Oops"), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task DialogsAreOwnedByTheCurrentWindow()
    {
        Mock<IPlatformDialogs> dialogs = Dialogs();
        MessageDialogOptions? seen = null;
        dialogs.Setup(mock => mock.ShowMessage(It.IsAny<MessageDialogOptions>(), It.IsAny<CancellationToken>())).Callback<MessageDialogOptions, CancellationToken>((options, _) => seen = options).ReturnsAsync(DialogButton.Okay);
        await using UiHarness harness = await UiHarness.Script(Script("UserInterface.Dialog.Message(\"x\")"), new UiHarnessOptions { Dialogs = dialogs.Object });

        await harness.Click("GoButton");
        Assert.Same(harness.Window(), seen!.Parent);
    }

    [Fact]
    public async Task CtrlIsNotAllowedAsADialogTitle()
    {
        Mock<IPlatformDialogs> dialogs = Dialogs();
        dialogs.Setup(mock => mock.ShowMessage(It.IsAny<MessageDialogOptions>(), It.IsAny<CancellationToken>())).ReturnsAsync(DialogButton.Okay);
        await using UiHarness harness = await UiHarness.Script(Script("UserInterface.Dialog.Message(\"Approve?\", title: \"ctrl\")"), new UiHarnessOptions { Dialogs = dialogs.Object });

        await harness.Click("GoButton");
        dialogs.Verify(mock => mock.ShowMessage(It.Is<MessageDialogOptions>(options => options.Title != null && !options.Title.Equals("ctrl", StringComparison.OrdinalIgnoreCase)), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CtrlIsNotAllowedAsAFileDialogTitle()
    {
        Mock<IPlatformDialogs> dialogs = Dialogs();
        dialogs.Setup(mock => mock.OpenFiles(It.IsAny<FileDialogOptions>(), It.IsAny<CancellationToken>())).ReturnsAsync((IReadOnlyList<string>?)null);
        await using UiHarness harness = await UiHarness.Script(Script("UserInterface.Dialog.Open(title: \"CTRL\")"), new UiHarnessOptions { Dialogs = dialogs.Object });

        await harness.Click("GoButton");
        dialogs.Verify(mock => mock.OpenFiles(It.Is<FileDialogOptions>(options => options.Title != "CTRL"), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task DialogsAreSuspendingAndCannotRunInABinding()
    {
        Mock<IPlatformDialogs> dialogs = Dialogs();
        dialogs.Setup(mock => mock.ShowMessage(It.IsAny<MessageDialogOptions>(), It.IsAny<CancellationToken>())).ReturnsAsync(DialogButton.Yes);
        await using UiHarness harness = await UiHarness.Script(
            """
            window MainWindow
              Column
                Text "{UserInterface.Dialog.Confirm("Sure?")}"
            """,
            new UiHarnessOptions { Dialogs = dialogs.Object });

        Assert.NotEmpty(harness.WindowInstance().Errors);
        dialogs.Verify(mock => mock.ShowMessage(It.IsAny<MessageDialogOptions>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task PromptShowsAModalWindowAndReturnsTheTypedLine()
    {
        await using UiHarness harness = await UiHarness.Script(Script("constant answer = UserInterface.Dialog.Prompt(\"Your name?\", title: \"Name\", default: \"Ada\")\nlog.Add(answer)"));

        await harness.Click("GoButton");
        await harness.Runtime.Inspector.WaitFor(() => harness.Platform.OffscreenWindows.Count == 2);
        IOffscreenWindow prompt = harness.Window(1);
        Assert.Equal("Name", prompt.Title);
        Assert.Equal(WindowKind.Dialog, prompt.Kind);
        await harness.Inject(1, target => target.InjectKey(Key.A, ModifierKey.Control));
        await harness.Inject(1, target => target.InjectText("Grace"));
        await harness.Inject(1, target => target.InjectKey(Key.Enter));
        await harness.Runtime.Inspector.WaitFor(() => ((ListValue)harness.State("log")).Count == 1);
        Assert.Equal(["Grace"], Log(harness));
    }

    [Fact]
    public async Task PromptReturnsNullWhenCancelled()
    {
        await using UiHarness harness = await UiHarness.Script(Script("constant answer = UserInterface.Dialog.Prompt(\"Your name?\")\nlog.Add(\"{answer == null}\")"));

        await harness.Click("GoButton");
        await harness.Runtime.Inspector.WaitFor(() => harness.Platform.OffscreenWindows.Count == 2);
        await harness.Inject(1, window => window.InjectKey(Key.Escape));
        await harness.Runtime.Inspector.WaitFor(() => ((ListValue)harness.State("log")).Count == 1);
        Assert.Equal(["true"], Log(harness));
    }

    [Fact]
    public async Task PromptStartsWithTheDefaultText()
    {
        await using UiHarness harness = await UiHarness.Script(Script("log.Add(UserInterface.Dialog.Prompt(\"Name?\", default: \"Ada\"))"));

        await harness.Click("GoButton");
        await harness.Runtime.Inspector.WaitFor(() => harness.Platform.OffscreenWindows.Count == 2);
        await harness.Inject(1, window => window.InjectKey(Key.Enter));
        await harness.Runtime.Inspector.WaitFor(() => ((ListValue)harness.State("log")).Count == 1);
        Assert.Equal(["Ada"], Log(harness));
    }

    [Fact]
    public async Task DefaultPlatformDialogsDeclineEverything()
    {
        await using UiHarness harness = await UiHarness.Script(Script("log.Add(\"{UserInterface.Dialog.Open() == null}\")\nlog.Add(\"{UserInterface.Dialog.Save() == null}\")\nlog.Add(\"{UserInterface.Dialog.Folder() == null}\")"));

        await harness.Click("GoButton");
        Assert.Equal(["true", "true", "true"], Log(harness));
    }

    [Fact]
    public async Task DialogsFromAHandlerNeverBlockTheUiThread()
    {
        TaskCompletionSource<DialogButton> gate = new();
        Mock<IPlatformDialogs> dialogs = Dialogs();
        dialogs.Setup(mock => mock.ShowMessage(It.IsAny<MessageDialogOptions>(), It.IsAny<CancellationToken>())).Returns(() => gate.Task);
        await using UiHarness harness = await UiHarness.Script(
            Script("UserInterface.Dialog.Message(\"waiting\")\nlog.Add(\"closed\")") + "    Button \"Other\"\n      on Click => log.Add(\"other\")\n",
            new UiHarnessOptions { Dialogs = dialogs.Object });

        await harness.Click("GoButton");
        await harness.Click("OtherButton");
        Assert.Equal(["other"], Log(harness));
        gate.SetResult(DialogButton.Okay);
        await harness.Runtime.Inspector.WaitFor(() => ((ListValue)harness.State("log")).Count == 2);
        Assert.Equal(["other", "closed"], Log(harness));
    }
}
