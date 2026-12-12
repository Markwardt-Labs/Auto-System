namespace Markwardt.ControlScript;

/// <summary>
/// The methods and properties of <c>Set</c>.
/// </summary>
/// <param name="operations">The value operations.</param>
internal sealed class SetLibrary(IValueOperations operations) : IBuiltinLibrary
{
    private readonly string type = "Set";

    /// <inheritdoc />
    public void Register(IBuiltinRegistry registry)
    {
        registry.Property(type, "Length", "The number of items.", value => ((SetValue)value).Count);
        registry.MethodSlot(type, "Add(...items)", "Adds items and returns whether the set changed.", arguments =>
        {
            SetValue set = arguments.Self<SetValue>();
            bool changed = false;
            foreach (ScriptValue item in arguments.As<ListValue>(0).Items)
            {
                changed |= set.Add(item);
            }

            return changed;
        });
        registry.MethodSlot(type, "Remove(item)", "Removes an item and returns whether the set changed.", arguments => arguments.Self<SetValue>().Remove(arguments[0]));
        registry.MethodSlot(type, "Clear()", "Removes every item.", arguments =>
        {
            arguments.Self<SetValue>().Clear();
            return NullValue.Instance;
        });
        registry.MethodSlot(type, "Contains(item)", "Membership test.", arguments => arguments.Self<SetValue>().Contains(arguments[0]));
        registry.MethodSlot(type, "Union(other)", "A new set of the items of both.", arguments => SetValue.Of(arguments.Self<SetValue>().Items.Concat(Other(arguments))));
        registry.MethodSlot(type, "Intersect(other)", "A new set of the items in both.", arguments =>
        {
            SetValue other = SetValue.Of(Other(arguments));
            return SetValue.Of(arguments.Self<SetValue>().Items.Where(other.Contains));
        });
        registry.MethodSlot(type, "Subtract(other)", "A new set of the items not in the other.", arguments =>
        {
            SetValue other = SetValue.Of(Other(arguments));
            return SetValue.Of(arguments.Self<SetValue>().Items.Where(item => !other.Contains(item)));
        });
        registry.MethodSlot(type, "ToList()", "A list in insertion order.", arguments => ListValue.Of(arguments.Self<SetValue>().Items));
        registry.TransientMethods(type, ["Remove", "Contains"]);
    }

    private List<ScriptValue> Other(BoundArguments arguments)
        => [.. operations.Iterate(arguments[0])];
}
