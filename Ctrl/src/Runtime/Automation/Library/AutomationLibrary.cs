namespace Markwardt.ControlScript;

/// <summary>
/// Registers the <c>Automation</c> namespace: driving the windows of a test instance as a user would, stubbing functions, moving time and restarting the instance.
/// </summary>
/// <param name="host">Gets the services of the run the library is registered for.</param>
internal sealed class AutomationLibrary(IAutomationHost host) : IBuiltinLibrary
{
    private readonly string owner = "Automation";

    /// <inheritdoc />
    public void Register(IBuiltinRegistry registry)
    {
        registry.FunctionTaskSlot(owner, "FindText(text, window = null)", "The first node whose displayed text equals the text. Throws NotFoundError, listing the texts that do exist, when there is none.", async (arguments, token) =>
            await Guard().Ui.FindText(arguments.Text(0), Optional(arguments, 1), token));
        Pointer(registry, "Click", UiInputKind.Click, "Clicks the node at its center.");
        Pointer(registry, "DoubleClick", UiInputKind.DoubleClick, "Double clicks the node at its center.");
        Pointer(registry, "RightClick", UiInputKind.RightClick, "Clicks the node at its center with the right button.");
        Pointer(registry, "Hover", UiInputKind.Hover, "Moves the pointer to the center of the node.");
        registry.FunctionTaskSlot(owner, "TypeText(node, text, replace = true)", "Focuses the node and types the text, replacing what the node held unless replace is false.", async (arguments, token) =>
        {
            await Guard().Ui.TypeText(arguments[0], arguments.Text(1), arguments.Condition(2), token);
            return NullValue.Instance;
        });
        registry.FunctionTaskSlot(owner, "Select(node, value)", "Chooses a value in a Dropdown, a row in a ListView or TableView (by item), or a tab in a TabView.", async (arguments, token) =>
        {
            await Guard().Ui.Select(arguments[0], arguments[1], token);
            return NullValue.Instance;
        });
        registry.FunctionTaskSlot(owner, "Text(node)", "The text the node currently displays.", async (arguments, token) =>
            new TextValue(await Guard().Ui.Text(arguments[0], token)));
        registry.FunctionTaskSlot(owner, "PressKey(key, modifiers = [])", "Sends a key to the focused node.", async (arguments, token) =>
        {
            await Guard().Ui.PressKey(arguments[0], arguments[1], token);
            return NullValue.Instance;
        });
        registry.FunctionTaskSlot(owner, "Scroll(node, deltaX = 0, deltaY = 0)", "Wheel input over the node.", async (arguments, token) =>
        {
            await Guard().Ui.Scroll(arguments[0], arguments.Number(1), arguments.Number(2), token);
            return NullValue.Instance;
        });
        registry.FunctionTaskSlot(owner, "Focus(node)", "Moves keyboard focus to the node.", async (arguments, token) =>
        {
            await Guard().Ui.Focus(arguments[0], token);
            return NullValue.Instance;
        });
        registry.FunctionTaskSlot(owner, "Screenshot(window = null, path = null)", "Renders a window to a PNG and returns the path.", async (arguments, token) =>
            new TextValue(await Guard().Ui.Screenshot(Optional(arguments, 0), arguments.OptionalText(1), token)));
        registry.FunctionTaskSlot(owner, "Tree(window = null)", "A text outline of the window's nodes: kind, Name, position and size, and the properties that matter (text, value, checked, enabled).", async (arguments, token) =>
            new TextValue(await Guard().Ui.Tree(Optional(arguments, 0), token)));
        registry.FunctionTaskSlot(owner, "WaitUntil(condition, timeout = 5Seconds)", "Suspends until the function returns true. Virtual time passes while waiting. Throws TimeoutError otherwise.", async (arguments, token) =>
        {
            IAutomationHost current = Guard();
            await current.Time.WaitUntil(arguments.Callable(0), arguments.As<DurationValue>(1).ToTimeSpan(), token);
            return NullValue.Instance;
        }, true);
        registry.FunctionSlot(owner, "Stub(target, replacement)", "Replaces a built-in or script function for the rest of the test with another function, which may declare fewer parameters than the original.", arguments =>
        {
            Guard().Stubs.Install(arguments[0], arguments[1]);
            return NullValue.Instance;
        });
        registry.FunctionSlot(owner, "CallsTo(target)", "The argument lists of every call made to a stubbed function so far, as a list of lists, in parameter order with defaults filled in.", arguments =>
            Guard().Stubs.CallsTo(arguments[0]));
        registry.FunctionSlot(owner, "Windows()", "The Window handles currently open, including those opened with Open.", _ =>
            Guard().Ui.Windows());
        registry.FunctionTaskSlot(owner, "SetValue(node, value)", "Sets the value of a Slider, DatePicker, CheckBox, Switch or Input as a user would, firing its Change event.", async (arguments, token) =>
        {
            await Guard().Ui.SetValue(arguments[0], arguments[1], token);
            return NullValue.Instance;
        });
        registry.FunctionSlot(owner, "Restart(stored = null)", "Stops the test's instance and starts the file again; stored is a map from persisted state name to a saved value in the form it has in the storage file. The rest of the test continues in the new instance.", arguments =>
        {
            ITestSession session = Guard().Session;
            session.RequestRestart(Stored(arguments[0]));
            throw new TestRestartException();
        });
        registry.FunctionTaskSlot(owner, "AdvanceTime(duration)", "Moves the virtual clock forward, firing due timers in order.", async (arguments, token) =>
        {
            await Guard().Time.Advance(arguments.As<DurationValue>(0).ToTimeSpan(), token);
            return NullValue.Instance;
        });
    }

    private void Pointer(IBuiltinRegistry registry, string name, UiInputKind kind, string summary)
        => registry.FunctionTaskSlot(owner, $"{name}(node)", summary, async (arguments, token) =>
        {
            await Guard().Ui.Pointer(kind, arguments[0], token);
            return NullValue.Instance;
        });

    private IAutomationHost Guard()
        => host.IsTest ? host : throw ScriptException.UnsupportedError("Automation works only in test entities run by ctrl test");

    private ScriptValue? Optional(BoundArguments arguments, int index)
        => arguments.IsNull(index) ? null : arguments[index];

    private IReadOnlyDictionary<string, ScriptValue>? Stored(ScriptValue value)
        => value switch
        {
            NullValue => null,
            MapValue map => map.Entries,
            _ => throw ScriptException.TypeError($"Automation.Restart takes a map of saved values but got {value.TypeName}"),
        };
}
