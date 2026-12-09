namespace Markwardt.ControlScript.Tests;

public sealed class UiLibraryTests
{
    public UiLibraryTests()
    {
        windows.SetupGet(mock => mock.Registry).Returns(registry.Object);
        registry.SetupGet(mock => mock.Windows).Returns([]);
        context.SetupGet(mock => mock.Permissions).Returns(gate.Object);
        runtime.SetupGet(mock => mock.Themes).Returns(themes.Object);
        runtime.SetupGet(mock => mock.Windows).Returns(windows.Object);
        runtime.SetupGet(mock => mock.Dialogs).Returns(dialogs.Object);
        runtime.SetupGet(mock => mock.Clipboard).Returns(clipboard.Object);
        runtime.SetupGet(mock => mock.Notifier).Returns(notifier.Object);
        runtime.SetupGet(mock => mock.Graph).Returns(graph.Object);
        runtime.SetupGet(mock => mock.Context).Returns(context.Object);
        UiRuntimeAccessor accessor = new() { Fallback = runtime.Object };
        new UiLibrary(accessor).Register(builtins);
    }

    private readonly Mock<IUiRuntime> runtime = new();
    private readonly Mock<IUiThemeService> themes = new();
    private readonly Mock<IWindowManager> windows = new();
    private readonly Mock<IWindowRegistry> registry = new();
    private readonly Mock<IUiDialogs> dialogs = new();
    private readonly Mock<IUiClipboard> clipboard = new();
    private readonly Mock<INotifier> notifier = new();
    private readonly Mock<IReactiveGraph> graph = new();
    private readonly Mock<IInstanceContext> context = new();
    private readonly Mock<IPermissionGate> gate = new();
    private readonly IBuiltinRegistry builtins = new IBuiltinRegistry.Factory().Create();

    private ValueTask<ScriptValue> Call(string owner, string name, params ScriptValue[] arguments)
        => builtins.FindFunction(owner, name)!.Invoke(null, CallArguments.Of(arguments));

    [Fact]
    public async Task SetThemeActivatesTheThemeOnTheInstance()
    {
        ScriptValue theme = new ThemeValue("Light");

        await Call("UserInterface", "SetTheme", theme);

        themes.Verify(mock => mock.SetTheme(theme), Times.Once);
        graph.Verify(mock => mock.EnsureMayMutate("UserInterface.SetTheme"), Times.Once);
    }

    [Fact]
    public async Task SetThemeInsideABindingIsRefused()
    {
        graph.Setup(mock => mock.EnsureMayMutate(It.IsAny<string>())).Throws(ScriptException.ValueError("not in a binding"));

        await Assert.ThrowsAsync<ScriptException>(async () => await Call("UserInterface", "SetTheme", new ThemeValue("Dark")));

        themes.Verify(mock => mock.SetTheme(It.IsAny<ScriptValue>()), Times.Never);
    }

    [Fact]
    public async Task OpenRejectsAnythingThatIsNotAWindowEntity()
    {
        ScriptException exception = await Assert.ThrowsAsync<ScriptException>(async () => await Call("UserInterface", "Open", new IntegerValue(3)));

        Assert.Equal("TypeError", exception.Error.Kind.Name);
    }

    [Fact]
    public async Task WindowsListsTheHandlesOfTheOpenWindows()
    {
        Mock<IWindowInstance> window = new();
        Mock<IWindowCloser> closer = new();
        window.SetupGet(mock => mock.Definition).Returns(new WindowDefinition
        {
            Name = "W",
            ModulePath = "/m.ctrl",
            Scope = new Mock<IScriptScope>().Object,
            Span = default,
            Syntax = new WindowSyntax { Span = default, Name = "W", Parameters = [], Items = [] },
        });
        WindowHandle handle = new(window.Object);
        window.SetupGet(mock => mock.Handle).Returns(handle);
        registry.SetupGet(mock => mock.Windows).Returns([window.Object]);

        ScriptValue listed = await Call("UserInterface", "Windows");

        Assert.Same(handle, Assert.Single(((ListValue)listed).Items));
    }

    [Fact]
    public async Task NotifyBuildsANotificationFromTheArguments()
    {
        Notification? sent = null;
        notifier.Setup(mock => mock.Notify(It.IsAny<Notification>(), It.IsAny<CancellationToken>())).Callback<Notification, CancellationToken>((notification, _) => sent = notification).Returns(ValueTask.CompletedTask);

        await Call("Desktop", "Notify", new StringValue("Title"), new StringValue("Body"));

        Assert.Equal("Title", sent!.Title);
        Assert.Equal("Body", sent.Body);
        Assert.Equal("Normal", sent.Urgency);
    }

    [Fact]
    public async Task NotifyChecksThatTheCallerMaySuspend()
    {
        notifier.Setup(mock => mock.Notify(It.IsAny<Notification>(), It.IsAny<CancellationToken>())).Returns(ValueTask.CompletedTask);

        await Call("Desktop", "Notify", new StringValue("T"));

        graph.Verify(mock => mock.EnsureMaySuspend("Desktop.Notify"), Times.Once);
    }

    [Fact]
    public async Task ClipboardReadChecksTheClipboardReadPermission()
    {
        clipboard.Setup(mock => mock.Read(It.IsAny<CancellationToken>())).ReturnsAsync("text");

        ScriptValue read = await Call("Desktop.Clipboard", "Read");

        Assert.Equal("text", ((StringValue)read).Text);
        gate.Verify(mock => mock.Require("ClipboardRead", It.IsAny<string>()), Times.Once);
    }

    [Fact]
    public async Task ClipboardReadIsRefusedWithoutThePermission()
    {
        gate.Setup(mock => mock.Require("ClipboardRead", It.IsAny<string>())).Throws(ScriptException.PermissionError("denied"));

        ScriptException exception = await Assert.ThrowsAsync<ScriptException>(async () => await Call("Desktop.Clipboard", "Read"));

        Assert.Equal("PermissionError", exception.Error.Kind.Name);
        clipboard.Verify(mock => mock.Read(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ClipboardWriteChecksTheClipboardWritePermissionAndWrites()
    {
        clipboard.Setup(mock => mock.Write(It.IsAny<string>(), It.IsAny<CancellationToken>())).Returns(ValueTask.CompletedTask);

        await Call("Desktop.Clipboard", "Write", new StringValue("copied"));

        gate.Verify(mock => mock.Require("ClipboardWrite", It.IsAny<string>()), Times.Once);
        clipboard.Verify(mock => mock.Write("copied", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ClipboardWriteIsRefusedWithoutThePermission()
    {
        gate.Setup(mock => mock.Require("ClipboardWrite", It.IsAny<string>())).Throws(ScriptException.PermissionError("denied"));

        await Assert.ThrowsAsync<ScriptException>(async () => await Call("Desktop.Clipboard", "Write", new StringValue("x")));

        clipboard.Verify(mock => mock.Write(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ClipboardClearNeedsTheWritePermission()
    {
        clipboard.Setup(mock => mock.Clear(It.IsAny<CancellationToken>())).Returns(ValueTask.CompletedTask);

        await Call("Desktop.Clipboard", "Clear");

        gate.Verify(mock => mock.Require("ClipboardWrite", It.IsAny<string>()), Times.Once);
        clipboard.Verify(mock => mock.Clear(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ConfirmIsTrueForYesAndOkay()
    {
        dialogs.Setup(mock => mock.ShowMessage(It.IsAny<MessageDialogOptions>(), It.IsAny<CancellationToken>())).ReturnsAsync(DialogButton.Yes);

        ScriptValue answer = await Call("UserInterface.Dialog", "Confirm", new StringValue("Sure?"));

        Assert.True(((BooleanValue)answer).Value);
        dialogs.Verify(mock => mock.ShowMessage(It.Is<MessageDialogOptions>(options => options.Buttons.SequenceEqual(new[] { DialogButton.Yes, DialogButton.No })), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ConfirmIsFalseForNo()
    {
        dialogs.Setup(mock => mock.ShowMessage(It.IsAny<MessageDialogOptions>(), It.IsAny<CancellationToken>())).ReturnsAsync(DialogButton.No);

        Assert.False(((BooleanValue)await Call("UserInterface.Dialog", "Confirm", new StringValue("Sure?"))).Value);
    }

    [Fact]
    public async Task PromptReturnsNullForACancelledDialog()
    {
        dialogs.Setup(mock => mock.Prompt(It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync((string?)null);

        Assert.IsType<NullValue>(await Call("UserInterface.Dialog", "Prompt", new StringValue("Name?")));
    }

    [Fact]
    public async Task PromptPassesTheDefaultText()
    {
        dialogs.Setup(mock => mock.Prompt(It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync("typed");
        CallArguments arguments = new() { Positional = [new StringValue("Name?")], Named = [new KeyValuePair<string, ScriptValue>("default", new StringValue("Ada"))] };

        ScriptValue answer = await builtins.FindFunction("UserInterface.Dialog", "Prompt")!.Invoke(null, arguments);

        Assert.Equal("typed", ((StringValue)answer).Text);
        dialogs.Verify(mock => mock.Prompt("Name?", null, "Ada", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task OpenPassesTheFiltersAndReturnsTheChosenPaths()
    {
        dialogs.Setup(mock => mock.OpenFiles(It.IsAny<FileDialogOptions>(), It.IsAny<CancellationToken>())).ReturnsAsync(["/a", "/b"]);

        ScriptValue chosen = await Call("UserInterface.Dialog", "Open");

        Assert.Equal(["/a", "/b"], ((ListValue)chosen).Items.Select(item => item.ToText()));
    }

    [Fact]
    public async Task OpenReturnsNullWhenCancelled()
    {
        dialogs.Setup(mock => mock.OpenFiles(It.IsAny<FileDialogOptions>(), It.IsAny<CancellationToken>())).ReturnsAsync((IReadOnlyList<string>?)null);

        Assert.IsType<NullValue>(await Call("UserInterface.Dialog", "Open"));
    }

    [Fact]
    public async Task SaveAndFolderReturnPathsOrNull()
    {
        dialogs.Setup(mock => mock.SaveFile(It.IsAny<FileDialogOptions>(), It.IsAny<CancellationToken>())).ReturnsAsync("/out");
        dialogs.Setup(mock => mock.PickFolder(It.IsAny<FileDialogOptions>(), It.IsAny<CancellationToken>())).ReturnsAsync((string?)null);

        Assert.Equal("/out", ((StringValue)await Call("UserInterface.Dialog", "Save")).Text);
        Assert.IsType<NullValue>(await Call("UserInterface.Dialog", "Folder"));
    }

    [Fact]
    public async Task ErrorShowsAnErrorDialog()
    {
        dialogs.Setup(mock => mock.ShowMessage(It.IsAny<MessageDialogOptions>(), It.IsAny<CancellationToken>())).ReturnsAsync(DialogButton.Okay);

        ScriptValue result = await Call("UserInterface.Dialog", "Error", new StringValue("bad"));

        Assert.IsType<NullValue>(result);
        dialogs.Verify(mock => mock.ShowMessage(It.Is<MessageDialogOptions>(options => options.IsError && options.Text == "bad"), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task EveryDialogChecksThatTheCallerMaySuspend()
    {
        dialogs.Setup(mock => mock.ShowMessage(It.IsAny<MessageDialogOptions>(), It.IsAny<CancellationToken>())).ReturnsAsync(DialogButton.Okay);

        await Call("UserInterface.Dialog", "Message", new StringValue("hi"));

        graph.Verify(mock => mock.EnsureMaySuspend("UserInterface.Dialog.Message"), Times.Once);
    }

    [Fact]
    public void TheUiRecordsAndEnumerationsAreRegistered()
    {
        Assert.NotNull(builtins.FindRecord("Shadow"));
        Assert.NotNull(builtins.FindRecord("FileFilter"));
        Assert.NotNull(builtins.FindRecord("DropdownOption"));
        Assert.NotNull(builtins.FindEnumeration("WindowButton"));
    }

    [Fact]
    public void TypesThatAnotherLibraryAlreadyDefinedAreNotRedefined()
    {
        IBuiltinRegistry other = new IBuiltinRegistry.Factory().Create();
        other.Register(UiTypes.Shadow);

        new UiLibrary(new UiRuntimeAccessor()).Register(other);

        Assert.Same(UiTypes.Shadow, other.FindRecord("Shadow"));
    }
}
