namespace Markwardt.ControlScript;

/// <summary>
/// Registers the user interface part of the library: <c>UserInterface</c> (<c>SetTheme</c>, <c>Open</c>, <c>Windows</c> and the <c>Dialog</c> functions), <c>Desktop.Notify</c>, <c>Desktop.Clipboard</c>, and the records and enumerations the widgets use. Every function reaches the instance it runs for through the accessor.
/// </summary>
/// <param name="accessor">Finds the UI runtime of the calling instance.</param>
internal sealed class UiLibrary(IUiRuntimeAccessor accessor) : IBuiltinLibrary
{
    /// <inheritdoc />
    public void Register(IBuiltinRegistry registry)
    {
        if (registry.FindEnumeration("WindowButton") is null)
        {
            registry.Register(UiTypes.WindowButton);
        }

        foreach (RecordType record in new[] { UiTypes.Shadow, UiTypes.FileFilter, UiTypes.DropdownOption })
        {
            if (registry.FindRecord(record.Name) is null)
            {
                registry.Register(record);
            }
        }

        string owner = "UserInterface";
        registry.FunctionSlot(owner, "SetTheme(theme)", "Activates a theme for the instance: Dark, Light or a theme entity.", arguments =>
        {
            IUiRuntime runtime = accessor.Current;
            runtime.Graph.EnsureMayMutate("UserInterface.SetTheme");
            runtime.Themes.SetTheme(arguments[0]);
            return NullValue.Instance;
        });
        registry.FunctionTaskSlot(owner, "Open(window, ...arguments, **options)", "Opens a window entity with the given arguments, like Window.Open(...), and returns its Window handle.", async (arguments, token) =>
        {
            IUiRuntime runtime = accessor.Current;
            runtime.Graph.EnsureMayMutate("UserInterface.Open");
            if (arguments[0] is not EntityValue { Definition: WindowDefinition definition })
            {
                throw ScriptException.TypeError($"UserInterface.Open needs a window but got {arguments[0].TypeName}");
            }

            return await runtime.Windows.Open(definition, new CallArguments { Positional = arguments.As<ListValue>(1).Items, Named = arguments.ExtraNamed }, token);
        });
        registry.FunctionSlot(owner, "Windows()", "The Window handles of the open windows of this script.", _ => ListValue.Of(accessor.Current.Windows.Registry.Windows.Select(window => (ScriptValue)window.Handle)));
        registry.Constant(owner, "Dialog", "The native dialogs.", new NamespaceValue("UserInterface.Dialog", registry));
        RegisterDialogs(registry);
        RegisterNotifications(registry);
        registry.Constant("Desktop", "Clipboard", "The text clipboard.", new NamespaceValue("Desktop.Clipboard", registry));
        RegisterClipboard(registry);
    }

    private void RegisterNotifications(IBuiltinRegistry registry)
        => registry.Register(new BuiltinFunction
        {
            Owner = "Desktop",
            Name = "Notify",
            Parameters = "Notify(title, body = \"\", urgency = NotificationUrgency.Normal, icon = null)".ParseSignature().Parameters,
            Summary = "Shows a desktop notification.",
            Suspends = true,
            Implementation = async (arguments, token) =>
            {
                IUiRuntime runtime = accessor.Current;
                runtime.Graph.EnsureMaySuspend("Desktop.Notify");
                await runtime.Notifier.Notify(
                    new Notification { Title = arguments.Text(0), Body = arguments.Text(1), Urgency = arguments[2] is EnumerationMember urgency ? urgency.Name : "Normal", Icon = arguments.OptionalText(3) },
                    token);
                return NullValue.Instance;
            },
        });

    private void RegisterClipboard(IBuiltinRegistry registry)
    {
        string owner = "Desktop.Clipboard";
        registry.FunctionTaskSlot(owner, "Read()", "Reads the clipboard text, which is empty when it holds none.", async (_, token) =>
        {
            IUiRuntime runtime = Permitted("ClipboardRead", "Reading the clipboard");
            return new TextValue(await runtime.Clipboard.Read(token));
        }, false, "ClipboardRead");
        registry.FunctionTaskSlot(owner, "Write(text)", "Replaces the clipboard text.", async (arguments, token) =>
        {
            await Permitted("ClipboardWrite", "Writing the clipboard").Clipboard.Write(arguments.Text(0), token);
            return NullValue.Instance;
        }, false, "ClipboardWrite");
        registry.FunctionTaskSlot(owner, "Clear()", "Empties the clipboard.", async (_, token) =>
        {
            await Permitted("ClipboardWrite", "Clearing the clipboard").Clipboard.Clear(token);
            return NullValue.Instance;
        }, false, "ClipboardWrite");
    }

    private IUiRuntime Permitted(string permission, string operation)
    {
        IUiRuntime runtime = accessor.Current;
        runtime.Context.Permissions.Require(permission, operation);
        return runtime;
    }

    private void RegisterDialogs(IBuiltinRegistry registry)
    {
        string owner = "UserInterface.Dialog";
        registry.FunctionTaskSlot(owner, "Open(title = null, allowMultiple = false, filters = [], startDirectory = null)", "Suspends. Native file chooser. Returns a list of paths, or null if cancelled.", async (arguments, token) =>
        {
            IReadOnlyList<string>? chosen = await Suspending("UserInterface.Dialog.Open").Dialogs.OpenFiles(FileOptions(arguments, 0, 3, 1, 2), token);
            return chosen is null ? NullValue.Instance : ListValue.Of(chosen.Select(path => (ScriptValue)new TextValue(path)));
        }, true);
        registry.FunctionTaskSlot(owner, "Save(title = null, fileName = null, filters = [], startDirectory = null)", "Suspends. Native save chooser. Returns one path or null.", async (arguments, token) =>
        {
            string? chosen = await Suspending("UserInterface.Dialog.Save").Dialogs.SaveFile(FileOptions(arguments, 0, 3, -1, 2) with { FileName = arguments.OptionalText(1) }, token);
            return chosen is null ? NullValue.Instance : new TextValue(chosen);
        }, true);
        registry.FunctionTaskSlot(owner, "Folder(title = null, startDirectory = null)", "Suspends. Native folder chooser. Returns a folder path or null.", async (arguments, token) =>
        {
            string? chosen = await Suspending("UserInterface.Dialog.Folder").Dialogs.PickFolder(new FileDialogOptions { Title = arguments.OptionalText(0), StartDirectory = arguments.OptionalText(1) }, token);
            return chosen is null ? NullValue.Instance : new TextValue(chosen);
        }, true);
        registry.FunctionTaskSlot(owner, "Message(text, title = null, buttons = null)", "Suspends. Shows a message with buttons and returns the pressed DialogButton.", async (arguments, token) =>
        {
            List<DialogButton> buttons = arguments[2] is ListValue list ? [.. list.Items.OfType<EnumerationMember>().Select(member => Enum.Parse<DialogButton>(member.Name))] : [DialogButton.Okay];
            DialogButton pressed = await Suspending("UserInterface.Dialog.Message").Dialogs.ShowMessage(new MessageDialogOptions { Text = arguments.Text(0), Title = arguments.OptionalText(1), Buttons = buttons.Count == 0 ? [DialogButton.Okay] : buttons }, token);
            return BuiltinEnumerations.Find("DialogButton")!.Member(pressed.ToString());
        }, true);
        registry.FunctionTaskSlot(owner, "Confirm(text, title = null)", "Suspends. Asks a yes or no question and returns true for the affirmative answer.", async (arguments, token) =>
        {
            DialogButton pressed = await Suspending("UserInterface.Dialog.Confirm").Dialogs.ShowMessage(new MessageDialogOptions { Text = arguments.Text(0), Title = arguments.OptionalText(1), Buttons = [DialogButton.Yes, DialogButton.No] }, token);
            return ConditionValue.Of(pressed is DialogButton.Yes or DialogButton.Okay);
        }, true);
        registry.FunctionTaskSlot(owner, "Error(text, title = null)", "Suspends. Shows an error message with an acknowledgement button.", async (arguments, token) =>
        {
            await Suspending("UserInterface.Dialog.Error").Dialogs.ShowMessage(new MessageDialogOptions { Text = arguments.Text(0), Title = arguments.OptionalText(1), IsError = true }, token);
            return NullValue.Instance;
        }, true);
        registry.FunctionTaskSlot(owner, "Prompt(text, title = null, default = \"\")", "Suspends. Asks for a line of text. Returns it, or null if cancelled.", async (arguments, token) =>
        {
            string? answer = await Suspending("UserInterface.Dialog.Prompt").Dialogs.Prompt(arguments.Text(0), arguments.OptionalText(1), arguments[2] is TextValue initial ? initial.Text : string.Empty, token);
            return answer is null ? NullValue.Instance : new TextValue(answer);
        }, true);
    }

    private IUiRuntime Suspending(string operation)
    {
        IUiRuntime runtime = accessor.Current;
        runtime.Graph.EnsureMaySuspend(operation);
        return runtime;
    }

    private FileDialogOptions FileOptions(BoundArguments arguments, int title, int directory, int multiple, int filters)
        => new()
        {
            Title = arguments.OptionalText(title),
            StartDirectory = arguments.OptionalText(directory),
            AllowMultiple = multiple >= 0 && arguments.Condition(multiple),
            Filters = arguments[filters] is ListValue list ? [.. list.Items.OfType<RecordValue>().Select(Filter)] : [],
        };

    private FileDialogFilter Filter(RecordValue record)
        => new()
        {
            Name = record.Get("Name").ToText(),
            Patterns = record.Get("Patterns") is ListValue patterns ? [.. patterns.Items.Select(pattern => pattern.ToText())] : [],
        };
}
