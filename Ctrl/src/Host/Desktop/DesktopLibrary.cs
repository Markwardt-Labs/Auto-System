namespace Markwardt.ControlScript;

/// <summary>
/// The <c>Desktop</c> namespace except notifications and the clipboard: capabilities, displays, applications, windows, input, screenshots, hotkeys and do-not-disturb. Every function checks its permission first and then the capability of the session, which throws <c>UnsupportedError</c> naming what is missing.
/// </summary>
/// <param name="accessor">Finds the calling instance.</param>
/// <param name="provider">Gives the probed session profile.</param>
/// <param name="applications">The installed applications.</param>
/// <param name="processes">Reads process facts.</param>
/// <param name="doNotDisturb">Controls do-not-disturb.</param>
internal sealed class DesktopLibrary(IInstanceContextAccessor accessor, IDesktopProvider provider, IDesktopApplications applications, IDesktopProcesses processes, IDoNotDisturbControl doNotDisturb) : IBuiltinLibrary
{
    private readonly int maximumHotkeys = 16;
    private readonly ConditionalWeakTable<IInstanceContext, HotkeyCounter> counters = [];

    private IInstanceContext Permitted(string permission, string operation)
    {
        IInstanceContext context = accessor.Current;
        context.Permissions.Require(permission, operation);
        return context;
    }

    private IDesktopBackend Backend(string capability)
    {
        provider.Profile.Require(capability);
        return provider.Profile.Backend;
    }

    private string WindowId(ScriptValue window)
        => window switch
        {
            StringValue text => text.Text,
            RecordValue { Type.Name: "DesktopWindow" } record => ((StringValue)record.Get("Identifier")).Text,
            _ => throw ScriptException.TypeError($"Expected a DesktopWindow or its identifier but got {window.TypeName}"),
        };

    private ScriptValue Record(DesktopWindowInfo window, bool isOwn)
        => DesktopRecords.DesktopWindow.Create(
            [
                new StringValue(window.Identifier),
                new StringValue(window.Title),
                new StringValue(window.ApplicationName),
                new IntegerValue(window.ProcessId),
                processes.CommandLine(window.ProcessId) is { } command ? new StringValue(command) : NullValue.Instance,
                new IntegerValue(window.X),
                new IntegerValue(window.Y),
                new IntegerValue(window.Width),
                new IntegerValue(window.Height),
                BooleanValue.Of(window.IsFocused),
                BooleanValue.Of(window.IsMinimized),
                BooleanValue.Of(window.IsMaximized),
                BooleanValue.Of(isOwn),
            ],
            []);

    private ScriptValue Record(DesktopEntry entry)
        => DesktopRecords.ApplicationInformation.Create([new StringValue(entry.Id), new StringValue(entry.Name), new StringValue(entry.Comment), new StringValue(entry.Icon)], []);

    private async ValueTask<List<DesktopWindowInfo>> Foreign(IDesktopBackend backend, bool includeOwn, CancellationToken cancellation = default)
        => [.. (await backend.Windows(cancellation)).Where(window => includeOwn || window.ProcessId != processes.OwnProcessId)];

    private int Integer(BoundArguments arguments, int index)
        => checked((int)arguments.Integer(index));

    private int? OptionalInteger(BoundArguments arguments, int index)
        => arguments.OptionalInteger(index) is long value ? checked((int)value) : null;

    private IReadOnlyList<string> Modifiers(BoundArguments arguments, int index)
    {
        EnumerationType type = BuiltinEnumerations.Find("ModifierKey")!;
        return [.. arguments.As<ListValue>(index).Items.Select(item => item is EnumerationMember member && member.Type == type ? member.Name : throw ScriptException.TypeError($"Modifiers are ModifierKey members but got {item.TypeName}"))];
    }

    private async ValueTask<string> Screenshot(BoundArguments arguments, CancellationToken cancellation = default)
    {
        IInstanceContext context = Permitted("CaptureScreen", "Capturing the screen");
        IDesktopBackend backend = Backend("CaptureScreen");
        string? destination = arguments.OptionalText(5) is { } given ? Path.GetFullPath(given, context.WorkingDirectory) : null;
        if (destination is not null)
        {
            context.Permissions.RequireWrite(destination, "Saving the screenshot");
        }

        DesktopCaptureRequest request = new() { Window = arguments.IsNull(0) ? null : WindowId(arguments[0]), X = OptionalInteger(arguments, 1), Y = OptionalInteger(arguments, 2), Width = OptionalInteger(arguments, 3), Height = OptionalInteger(arguments, 4) };
        string captured = await backend.Screenshot(request, cancellation);
        if (destination is null)
        {
            return captured;
        }

        try
        {
            File.Move(captured, destination, true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            File.Delete(captured);
            throw ScriptException.InputOutputError($"Cannot save the screenshot to '{destination}': {exception.Message}");
        }

        return destination;
    }

    private async ValueTask<ScriptValue> RegisterHotkey(BoundArguments arguments, CancellationToken cancellation = default)
    {
        IInstanceContext context = Permitted("GlobalHotkeys", "Registering a global hotkey");
        IDesktopBackend backend = Backend("GlobalHotkeys");
        EnumerationMember key = arguments.Member(0, BuiltinEnumerations.Key);
        IReadOnlyList<string> modifiers = Modifiers(arguments, 1);
        IScriptCallable action = arguments.Callable(2);
        bool functionKey = key.Name.Length is 2 or 3 && key.Name[0] == 'F' && char.IsAsciiDigit(key.Name[1]);
        if (modifiers.Count == 0 && !functionKey)
        {
            throw ScriptException.ValueError("A hotkey needs at least one modifier unless the key is a function key");
        }

        HotkeyCounter counter = counters.GetOrCreateValue(context);
        if (!counter.TryAdd(maximumHotkeys))
        {
            throw ScriptException.ValueError($"An instance can hold at most {maximumHotkeys} hotkeys");
        }

        SchedulerContext? scheduler = SynchronizationContext.Current as SchedulerContext;
        IDisposable? keepAlive = scheduler?.Scheduler.KeepAlive($"hotkey {key.Name}");
        IAsyncDisposable registration;
        try
        {
            registration = await backend.RegisterHotkey(key.Name, modifiers, () => Press(scheduler, action), cancellation);
        }
        catch
        {
            keepAlive?.Dispose();
            counter.Remove();
            throw;
        }

        HotkeyValue hotkey = new(registration, () =>
        {
            keepAlive?.Dispose();
            counter.Remove();
        });
        context.Resources.Track(hotkey);
        return hotkey;
    }

    private ValueTask Press(SchedulerContext? scheduler, IScriptCallable action)
    {
        if (scheduler is null)
        {
            return new ValueTask(Task.Run(async () => await action.Invoke(CallArguments.Empty)));
        }

        scheduler.Scheduler.Start(async token => await action.Invoke(CallArguments.Empty, token), "hotkey");
        return ValueTask.CompletedTask;
    }

    private async ValueTask<ScriptValue> Launch(ScriptValue application, CancellationToken cancellation = default)
    {
        string identifier = application switch
        {
            StringValue text => text.Text,
            RecordValue { Type.Name: "ApplicationInformation" } record => ((StringValue)record.Get("Identifier")).Text,
            _ => throw ScriptException.TypeError($"Expected an ApplicationInformation or its identifier but got {application.TypeName}"),
        };
        DesktopEntry entry = await Task.Run(() => applications.Find(identifier), cancellation) ?? throw ScriptException.NotFoundError($"There is no installed application '{identifier}'; use an Identifier from Desktop.Applications()");
        if (application is RecordValue given && !Record(entry).ValueEquals(given))
        {
            throw ScriptException.ValueError("A hand-built ApplicationInformation record cannot launch anything; pass an entry from Desktop.Applications() or its Identifier");
        }

        await applications.Launch(entry, cancellation);
        return NullValue.Instance;
    }

    private async ValueTask<ScriptValue> FindApplication(ScriptValue window, CancellationToken cancellation = default)
    {
        string name;
        string? command;
        if (window is RecordValue { Type.Name: "DesktopWindow" } record)
        {
            name = ((StringValue)record.Get("ApplicationName")).Text;
            command = record.Get("CommandLine") is StringValue text ? text.Text : null;
        }
        else
        {
            IDesktopBackend backend = Backend("ListWindows");
            string identifier = WindowId(window);
            DesktopWindowInfo found = (await backend.Windows(cancellation)).FirstOrDefault(candidate => candidate.Identifier == identifier) ?? throw ScriptException.NotFoundError($"The window {identifier} does not exist");
            name = found.ApplicationName;
            command = processes.CommandLine(found.ProcessId);
        }

        DesktopEntry? entry = await Task.Run(() => applications.ForWindow(name, command), cancellation);
        return entry is null ? NullValue.Instance : Record(entry);
    }

    private ScriptValue Capabilities()
    {
        IReadOnlySet<string> present = provider.Profile.Capabilities;
        return ListValue.Of(BuiltinEnumerations.Find("DesktopCapability")!.Members.Where(member => present.Contains(member.Name)).Select(member => (ScriptValue)member));
    }

    /// <inheritdoc />
    public void Register(IBuiltinRegistry registry)
    {
        foreach (RecordType record in new[] { DesktopRecords.DesktopWindow, DesktopRecords.DisplayInformation, DesktopRecords.ApplicationInformation })
        {
            if (registry.FindRecord(record.Name) is null)
            {
                registry.Register(record);
            }
        }

        string owner = "Desktop";
        EnumerationType capability = BuiltinEnumerations.Find("DesktopCapability")!;
        registry.Function(owner, "Supports(capability: DesktopCapability)", "Tells whether the session offers a DesktopCapability.", arguments => BooleanValue.Of(provider.Profile.Capabilities.Contains(arguments.Member(0, capability).Name)));
        registry.Function(owner, "Capabilities()", "The DesktopCapability members available now.", _ => Capabilities());
        registry.Register(new BuiltinProperty { Owner = owner, Name = "SessionKind", Summary = "The kind of desktop session.", IsStatic = true, Getter = _ => BuiltinEnumerations.Find("SessionKind")!.Member(provider.Profile.Session.Kind) });
        registry.Register(new BuiltinProperty { Owner = owner, Name = "Environment", Summary = "The desktop environment.", IsStatic = true, Getter = _ => BuiltinEnumerations.Find("DesktopEnvironment")!.Member(provider.Profile.Session.Environment) });
        registry.FunctionTask(owner, "Displays()", "A list of DisplayInformation records.", async (_, cancellation) => ListValue.Of((await provider.Profile.Backend.Displays(cancellation)).Select(display => (ScriptValue)DesktopRecords.DisplayInformation.Create(
            [new StringValue(display.Name), new IntegerValue(display.X), new IntegerValue(display.Y), new IntegerValue(display.Width), new IntegerValue(display.Height), new FloatValue(display.Scale), BooleanValue.Of(display.IsPrimary)], []))), true);
        registry.FunctionTask(owner, "Applications()", "A list of ApplicationInformation records.", async (_, cancellation) => ListValue.Of((await Task.Run(() => applications.List(), cancellation)).Select(Record)), true);
        registry.FunctionTask(owner, "Launch(application)", "Starts an application by its Identifier or ApplicationInformation record.", async (arguments, cancellation) =>
        {
            Permitted("ControlWindows", "Launching an application");
            return await Launch(arguments[0], cancellation);
        }, true, "ControlWindows");
        registry.FunctionTask(owner, "Windows(includeOwn = false)", "A list of DesktopWindow records.", async (arguments, cancellation) =>
        {
            Permitted("ReadWindows", "Listing windows");
            IDesktopBackend backend = Backend("ListWindows");
            return ListValue.Of((await Foreign(backend, arguments.Boolean(0), cancellation)).Select(window => Record(window, window.ProcessId == processes.OwnProcessId)));
        }, true, "ReadWindows");
        registry.FunctionTask(owner, "FindApplication(window)", "The ApplicationInformation of a window's application, or null.", async (arguments, cancellation) =>
        {
            Permitted("ReadWindows", "Finding the application of a window");
            return await FindApplication(arguments[0], cancellation);
        }, true, "ReadWindows");
        registry.FunctionTask(owner, "FindWindow(title = null, applicationName = null)", "The first matching DesktopWindow, or null.", async (arguments, cancellation) =>
        {
            Permitted("ReadWindows", "Finding a window");
            IDesktopBackend backend = Backend("ListWindows");
            string? title = arguments.OptionalText(0);
            string? application = arguments.OptionalText(1);
            foreach (DesktopWindowInfo window in await Foreign(backend, false, cancellation))
            {
                bool titleMatches = title is null || window.Title.Contains(title, StringComparison.OrdinalIgnoreCase);
                bool applicationMatches = application is null || window.ApplicationName.Contains(application, StringComparison.OrdinalIgnoreCase) || (processes.CommandLine(window.ProcessId) is { } command && Path.GetFileName(command.Split(' ')[0]).Contains(application, StringComparison.OrdinalIgnoreCase));
                if (titleMatches && applicationMatches)
                {
                    return Record(window, false);
                }
            }

            return NullValue.Instance;
        }, true, "ReadWindows");
        RegisterWindowControl(registry, owner, "FocusWindow", "Raises and focuses a window.", (backend, window, cancellation) => backend.Focus(window, cancellation));
        RegisterWindowControl(registry, owner, "CloseWindow", "Asks a window to close.", (backend, window, cancellation) => backend.Close(window, cancellation));
        RegisterWindowControl(registry, owner, "MinimizeWindow", "Minimizes a window.", (backend, window, cancellation) => backend.Minimize(window, cancellation));
        RegisterWindowControl(registry, owner, "MaximizeWindow", "Maximizes a window.", (backend, window, cancellation) => backend.Maximize(window, cancellation));
        RegisterWindowControl(registry, owner, "RestoreWindow", "Restores a minimized or maximized window.", (backend, window, cancellation) => backend.Restore(window, cancellation));
        registry.FunctionTask(owner, "MoveWindow(window, x, y, width = null, height = null)", "Moves and optionally resizes a window.", async (arguments, cancellation) =>
        {
            Permitted("ControlWindows", "Moving a window");
            IDesktopBackend backend = Backend("ControlWindows");
            await backend.Move(WindowId(arguments[0]), Integer(arguments, 1), Integer(arguments, 2), OptionalInteger(arguments, 3), OptionalInteger(arguments, 4), cancellation);
            return NullValue.Instance;
        }, true, "ControlWindows");
        registry.FunctionTask(owner, "SendKey(key: Key, modifiers: List<ModifierKey> = [])", "Presses and releases a key in the focused application.", async (arguments, cancellation) =>
        {
            Permitted("ControlInput", "Sending a key");
            IDesktopBackend backend = Backend("SendInput");
            await backend.SendKey(arguments.Member(0, BuiltinEnumerations.Key).Name, Modifiers(arguments, 1), cancellation);
            return NullValue.Instance;
        }, true, "ControlInput");
        registry.FunctionTask(owner, "TypeText(text)", "Types text in the focused application.", async (arguments, cancellation) =>
        {
            Permitted("ControlInput", "Typing text");
            IDesktopBackend backend = Backend("SendInput");
            await backend.TypeText(arguments.Text(0), cancellation);
            return NullValue.Instance;
        }, true, "ControlInput");
        registry.FunctionTask(owner, "MovePointer(x, y)", "Moves the pointer to a position in desktop space.", async (arguments, cancellation) =>
        {
            Permitted("ControlInput", "Moving the pointer");
            IDesktopBackend backend = Backend("SendInput");
            await backend.MovePointer(Integer(arguments, 0), Integer(arguments, 1), cancellation);
            return NullValue.Instance;
        }, true, "ControlInput");
        registry.FunctionTask(owner, "ClickPointer(button = MouseButton.Left, count = 1)", "Clicks a pointer button at the pointer position.", async (arguments, cancellation) =>
        {
            Permitted("ControlInput", "Clicking the pointer");
            IDesktopBackend backend = Backend("SendInput");
            int count = Integer(arguments, 1);
            await backend.ClickPointer(arguments.Member(0, BuiltinEnumerations.Find("MouseButton")!).Name, count >= 1 ? count : throw ScriptException.ValueError("The click count must be at least 1"), cancellation);
            return NullValue.Instance;
        }, true, "ControlInput");
        registry.FunctionTask(owner, "ScrollPointer(deltaX = 0, deltaY = 0)", "Scrolls at the pointer position.", async (arguments, cancellation) =>
        {
            Permitted("ControlInput", "Scrolling");
            IDesktopBackend backend = Backend("SendInput");
            await backend.ScrollPointer(Integer(arguments, 0), Integer(arguments, 1), cancellation);
            return NullValue.Instance;
        }, true, "ControlInput");
        registry.FunctionTask(owner, "PointerPosition()", "The pointer position as a Point record.", async (_, cancellation) =>
        {
            Permitted("ReadWindows", "Reading the pointer position");
            IDesktopBackend backend = Backend("SendInput");
            DesktopPoint point = await backend.PointerPosition(cancellation);
            return DesktopRecords.Point.Create([new IntegerValue(point.X), new IntegerValue(point.Y)], []);
        }, true, "ReadWindows");
        registry.FunctionTask(owner, "Screenshot(window = null, x = null, y = null, width = null, height = null, path = null)", "Saves a PNG of a window, a region or the desktop and returns its path.", async (arguments, cancellation) => new StringValue(await Screenshot(arguments, cancellation)), true, "CaptureScreen");
        registry.FunctionTask(owner, "RegisterHotkey(key: Key, modifiers: List<ModifierKey>, action)", "Calls the function when the key combination is pressed anywhere; returns a Hotkey handle.", async (arguments, cancellation) => await RegisterHotkey(arguments, cancellation), true, "GlobalHotkeys");
        registry.FunctionTask(owner, "GetDoNotDisturb()", "Whether the desktop's do-not-disturb mode is on.", async (_, cancellation) =>
        {
            provider.Profile.Require("DoNotDisturb");
            return BooleanValue.Of(await doNotDisturb.Get(cancellation));
        }, true);
        registry.FunctionTask(owner, "SetDoNotDisturb(enabled)", "Turns the desktop's do-not-disturb mode on or off.", async (arguments, cancellation) =>
        {
            provider.Profile.Require("DoNotDisturb");
            await doNotDisturb.Set(arguments.Boolean(0), cancellation);
            return NullValue.Instance;
        }, true);
        registry.MethodTask("Hotkey", "Unregister()", "Releases the hotkey.", async (arguments, _) =>
        {
            await arguments.Self<HotkeyValue>().Unregister();
            return NullValue.Instance;
        });
    }

    private void RegisterWindowControl(IBuiltinRegistry registry, string owner, string name, string summary, Func<IDesktopBackend, string, CancellationToken, ValueTask> action)
        => registry.FunctionTask(owner, $"{name}(window)", summary, async (arguments, cancellation) =>
        {
            Permitted("ControlWindows", summary);
            IDesktopBackend backend = Backend("ControlWindows");
            await action(backend, WindowId(arguments[0]), cancellation);
            return NullValue.Instance;
        }, true, "ControlWindows");

    private sealed class HotkeyCounter
    {
        private readonly Lock gate = new();
        private int count;

        /// <summary>
        /// Counts one more hotkey unless the maximum is reached.
        /// </summary>
        /// <param name="maximum">The most hotkeys allowed.</param>
        /// <returns>Whether the hotkey fits.</returns>
        public bool TryAdd(int maximum)
        {
            lock (gate)
            {
                if (count >= maximum)
                {
                    return false;
                }

                count++;
                return true;
            }
        }

        /// <summary>
        /// Counts one hotkey fewer.
        /// </summary>
        public void Remove()
        {
            lock (gate)
            {
                count = Math.Max(0, count - 1);
            }
        }
    }
}
