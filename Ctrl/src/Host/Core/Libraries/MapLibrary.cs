namespace Markwardt.ControlScript;

/// <summary>
/// The methods and properties of <c>Map</c>.
/// </summary>
internal sealed class MapLibrary : IBuiltinLibrary
{
    private readonly string type = "Map";

    private HashSet<string> Keys(BoundArguments arguments)
        => [.. arguments.As<ListValue>(0).Items.Select(key => key is TextValue text ? text.Text : throw ScriptException.TypeError($"A map key is Text but the value is {key.TypeName}"))];

    /// <inheritdoc />
    public void Register(IBuiltinRegistry registry)
    {
        registry.Property(type, "Length", "The number of entries.", value => ((MapValue)value).Count);
        registry.MethodSlot(type, "Keys()", "The keys as a list.", arguments => ListValue.Of(arguments.Self<MapValue>().Entries.Keys.Select(key => (ScriptValue)new TextValue(key))));
        registry.MethodSlot(type, "Values()", "The values as a list.", arguments => ListValue.Of(arguments.Self<MapValue>().Entries.Values));
        registry.MethodSlot(type, "Entries()", "A list of [key, value] pairs.", arguments => ListValue.Of(arguments.Self<MapValue>().Entries.Select(entry => (ScriptValue)ListValue.Of([new TextValue(entry.Key), entry.Value]))));
        registry.MethodSlot(type, "ContainsKey(key)", "Whether the key exists.", arguments => arguments.Self<MapValue>().Entries.ContainsKey(arguments.Text(0)));
        registry.MethodSlot(type, "Get(key, default = null)", "The value of a key, or the default.", arguments => arguments.Self<MapValue>().Entries.TryGetSlot(arguments.Text(0), out Slot value) ? value : arguments.GetSlot(1));
        registry.MethodSlot(type, "Set(key, value)", "Sets a key in place.", arguments =>
        {
            arguments.Self<MapValue>().Set(arguments.Text(0), arguments[1]);
            return NullValue.Instance;
        });
        registry.MethodSlot(type, "Remove(key)", "Removes a key and returns the old value or null.", arguments => arguments.Self<MapValue>().Remove(arguments.Text(0)));
        registry.MethodSlot(type, "Clear()", "Removes every entry.", arguments =>
        {
            arguments.Self<MapValue>().Clear();
            return NullValue.Instance;
        });
        registry.MethodSlot(type, "Update(other)", "Merges the other map into this one in place.", arguments =>
        {
            arguments.Self<MapValue>().Update(arguments.As<MapValue>(0));
            return NullValue.Instance;
        });
        registry.MethodSlot(type, "Merge(other)", "A new map with the entries of both; the other map wins.", arguments =>
            MapValue.Of(arguments.Self<MapValue>().Entries.Concat(arguments.As<MapValue>(0).Entries)));
        registry.MethodTaskSlot(type, "SelectValues(transform)", "A new map with every value transformed by transform(value, key).", async (arguments, cancellation) =>
        {
            MapValue result = new();
            foreach (KeyValuePair<string, Slot> entry in arguments.Self<MapValue>().Entries.ToSlotEntries())
            {
                result.Entries.SetSlot(entry.Key, await arguments.Callable(0).InvokeCallback(entry.Value, Slot.FromReference(new TextValue(entry.Key)), 2, cancellation));
            }

            return result;
        });
        registry.MethodTaskSlot(type, "Where(predicate)", "A new map of the entries accepted by predicate(key, value).", async (arguments, cancellation) =>
        {
            MapValue result = new();
            foreach (KeyValuePair<string, Slot> entry in arguments.Self<MapValue>().Entries.ToSlotEntries())
            {
                Slot verdict = await arguments.Callable(0).InvokeCallback(Slot.FromReference(new TextValue(entry.Key)), entry.Value, 2, cancellation);
                if (verdict.IsCondition && verdict.Condition)
                {
                    result.Entries.SetSlot(entry.Key, entry.Value);
                }
                else if (!verdict.IsCondition && !verdict.IsNull)
                {
                    throw ScriptException.TypeError($"A condition must be a Condition or null but is {verdict.Value!.TypeName}");
                }
            }

            return result;
        });
        registry.MethodSlot(type, "PickKeys(keys)", "A new map with only the listed keys.", arguments =>
        {
            HashSet<string> keys = Keys(arguments);
            return MapValue.Of(arguments.Self<MapValue>().Entries.Where(entry => keys.Contains(entry.Key)));
        });
        registry.MethodSlot(type, "OmitKeys(keys)", "A new map without the listed keys.", arguments =>
        {
            HashSet<string> keys = Keys(arguments);
            return MapValue.Of(arguments.Self<MapValue>().Entries.Where(entry => !keys.Contains(entry.Key)));
        });
        registry.MethodSlot(type, "Clone(deep = false)", "A copy; deep also copies nested lists, maps, sets and records.", arguments => Cloner.Clone(arguments.Receiver, arguments.Condition(0)));
        registry.TransientMethods(type, ["ContainsKey", "Get", "Set", "Remove"]);
    }
}
