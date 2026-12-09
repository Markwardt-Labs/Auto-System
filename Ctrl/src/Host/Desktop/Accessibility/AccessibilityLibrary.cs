namespace Markwardt.ControlScript;

/// <summary>
/// The <c>Accessibility</c> namespace and the <c>AccessibleElement</c> handle. Reading needs <c>ReadWindows</c>, acting needs <c>ControlInput</c>, and the session must have the <c>Accessibility</c> capability.
/// </summary>
/// <param name="accessor">Finds the calling instance.</param>
/// <param name="provider">Gives the probed session profile.</param>
/// <param name="backend">Reads and operates the accessibility tree.</param>
internal sealed class AccessibilityLibrary(IInstanceContextAccessor accessor, IDesktopProvider provider, IAccessibilityBackend backend) : IBuiltinLibrary
{
    private void Read(string operation)
    {
        accessor.Current.Permissions.Require("ReadWindows", operation);
        provider.Profile.Require("Accessibility");
    }

    private void Act(string operation)
    {
        accessor.Current.Permissions.Require("ControlInput", operation);
        provider.Profile.Require("Accessibility");
    }

    private string? Role(BoundArguments arguments, int index)
        => arguments.IsNull(index) ? null : arguments.Member(index, BuiltinEnumerations.Find("AccessibleRole")!).Name;

    private AccessibleElementValue Element(ScriptValue value)
        => value as AccessibleElementValue ?? throw ScriptException.TypeError($"Expected an AccessibleElement but got {value.TypeName}");

    private ScriptValue Wrap(AccessibleInfo info)
        => new AccessibleElementValue(info);

    private async ValueTask<ScriptValue> Search(AccessibleQuery query, CancellationToken cancellation = default)
    {
        IReadOnlyList<AccessibleInfo> found = await backend.Find(query, cancellation);
        return query.All ? ListValue.Of(found.Select(Wrap)) : found.Count == 0 ? NullValue.Instance : Wrap(found[0]);
    }

    private T Blocking<T>(Func<ValueTask<T>> work)
        => Task.Run(async () => await work()).GetAwaiter().GetResult();

    /// <inheritdoc />
    public void Register(IBuiltinRegistry registry)
    {
        string owner = "Accessibility";
        registry.FunctionTask(owner, "Applications()", "List of application names that expose an accessibility interface.", async (_, cancellation) =>
        {
            Read("Listing accessible applications");
            return ListValue.Of((await backend.Applications(cancellation)).Select(name => (ScriptValue)new StringValue(name)));
        }, true, "ReadWindows");
        registry.FunctionTask(owner, "Find(application = null, role: AccessibleRole? = null, name = null)", "The first element matching every given criterion, or null.", async (arguments, cancellation) =>
        {
            Read("Finding an accessible element");
            return await Search(new AccessibleQuery { Application = arguments.OptionalText(0), Role = Role(arguments, 1), Name = arguments.OptionalText(2) }, cancellation);
        }, true, "ReadWindows");
        registry.FunctionTask(owner, "FindAll(application = null, role: AccessibleRole? = null, name = null)", "Every element matching all given criteria.", async (arguments, cancellation) =>
        {
            Read("Finding accessible elements");
            return await Search(new AccessibleQuery { Application = arguments.OptionalText(0), Role = Role(arguments, 1), Name = arguments.OptionalText(2), All = true }, cancellation);
        }, true, "ReadWindows");
        registry.Property("AccessibleElement", "Name", "The accessible name.", value => new StringValue(Element(value).Info.Name));
        registry.Property("AccessibleElement", "Role", "The AccessibleRole, or null for a role the language does not name.", value => Element(value).Info.Role is { } role ? BuiltinEnumerations.Find("AccessibleRole")!.Member(role) : NullValue.Instance);
        registry.Property("AccessibleElement", "IsEnabled", "Whether the element is enabled.", value => BooleanValue.Of(Element(value).Info.IsEnabled));
        registry.Property("AccessibleElement", "IsFocused", "Whether the element has the keyboard focus.", value => BooleanValue.Of(Element(value).Info.IsFocused));
        registry.Property("AccessibleElement", "X", "The x position in desktop space.", value => new IntegerValue(Element(value).Info.X));
        registry.Property("AccessibleElement", "Y", "The y position in desktop space.", value => new IntegerValue(Element(value).Info.Y));
        registry.Property("AccessibleElement", "Width", "The width.", value => new IntegerValue(Element(value).Info.Width));
        registry.Property("AccessibleElement", "Height", "The height.", value => new IntegerValue(Element(value).Info.Height));
        registry.Property("AccessibleElement", "Text", "The text of the element, empty for none and for password fields.", value =>
        {
            Read("Reading accessible text");
            return new StringValue(Blocking(async () => await backend.Text(Element(value).Info.Reference)));
        });
        registry.Property("AccessibleElement", "Value", "The numeric value of the element, or null.", value =>
        {
            Read("Reading an accessible value");
            return Blocking(async () => await backend.Value(Element(value).Info.Reference)) is double number ? new FloatValue(number) : NullValue.Instance;
        });
        registry.Property("AccessibleElement", "Parent", "The parent element, or null for an application root.", value =>
        {
            Read("Reading the parent of an accessible element");
            return Blocking(async () => await backend.Parent(Element(value).Info.Reference)) is { } parent ? Wrap(parent) : NullValue.Instance;
        });
        registry.MethodTask("AccessibleElement", "Children()", "The child elements.", async (arguments, cancellation) =>
        {
            Read("Listing accessible children");
            return ListValue.Of((await backend.Children(arguments.Self<AccessibleElementValue>().Info.Reference, cancellation)).Select(Wrap));
        });
        registry.MethodTask("AccessibleElement", "Find(role: AccessibleRole? = null, name = null)", "The first descendant matching the criteria, or null.", async (arguments, cancellation) =>
        {
            Read("Finding an accessible element");
            return await Search(new AccessibleQuery { Root = arguments.Self<AccessibleElementValue>().Info.Reference, Role = Role(arguments, 0), Name = arguments.OptionalText(1) }, cancellation);
        });
        registry.MethodTask("AccessibleElement", "FindAll(role: AccessibleRole? = null, name = null)", "Every descendant matching the criteria.", async (arguments, cancellation) =>
        {
            Read("Finding accessible elements");
            return await Search(new AccessibleQuery { Root = arguments.Self<AccessibleElementValue>().Info.Reference, Role = Role(arguments, 0), Name = arguments.OptionalText(1), All = true }, cancellation);
        });
        RegisterAction(registry, "Click", "Performs the default action.", (element, cancellation) => backend.Click(element, cancellation));
        RegisterAction(registry, "Toggle", "Toggles a check box or toggle button.", (element, cancellation) => backend.Toggle(element, cancellation));
        RegisterAction(registry, "Select", "Selects the element in its parent.", (element, cancellation) => backend.Select(element, cancellation));
        RegisterAction(registry, "Focus", "Moves the keyboard focus to the element.", (element, cancellation) => backend.Focus(element, cancellation));
        registry.MethodTask("AccessibleElement", "SetText(text)", "Replaces the text of an editable element.", async (arguments, cancellation) =>
        {
            Act("Setting accessible text");
            await backend.SetText(arguments.Self<AccessibleElementValue>().Info.Reference, arguments.Text(0), cancellation);
            return NullValue.Instance;
        });
    }

    private void RegisterAction(IBuiltinRegistry registry, string name, string summary, Func<AccessibleRef, CancellationToken, ValueTask> action)
        => registry.MethodTask("AccessibleElement", $"{name}()", summary, async (arguments, cancellation) =>
        {
            Act(summary);
            await action(arguments.Self<AccessibleElementValue>().Info.Reference, cancellation);
            return NullValue.Instance;
        });
}
