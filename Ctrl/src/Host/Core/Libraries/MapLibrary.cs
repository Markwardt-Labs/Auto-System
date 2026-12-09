namespace Markwardt.ControlScript;

/// <summary>
/// The methods and properties of <c>Map</c>.
/// </summary>
internal sealed class MapLibrary : IBuiltinLibrary
{
    private readonly string type = "Map";

    private HashSet<string> Keys(BoundArguments arguments)
        => [.. arguments.As<ListValue>(0).Items.Select(key => key is StringValue text ? text.Text : throw ScriptException.TypeError($"A map key is a String but the value is {key.TypeName}"))];

    /// <inheritdoc />
    public void Register(IBuiltinRegistry registry)
    {
        registry.Property(type, "Length", "The number of entries.", value => new IntegerValue(((MapValue)value).Count));
        registry.Method(type, "Keys()", "The keys as a list.", arguments => ListValue.Of(arguments.Self<MapValue>().Entries.Keys.Select(key => (ScriptValue)new StringValue(key))));
        registry.Method(type, "Values()", "The values as a list.", arguments => ListValue.Of(arguments.Self<MapValue>().Entries.Values));
        registry.Method(type, "Entries()", "A list of [key, value] pairs.", arguments => ListValue.Of(arguments.Self<MapValue>().Entries.Select(entry => (ScriptValue)ListValue.Of([new StringValue(entry.Key), entry.Value]))));
        registry.Method(type, "ContainsKey(key)", "Whether the key exists.", arguments => arguments.Self<MapValue>().Entries.ContainsKey(arguments.Text(0)));
        registry.Method(type, "Get(key, default = null)", "The value of a key, or the default.", arguments => arguments.Self<MapValue>().Entries.TryGetValue(arguments.Text(0), out ScriptValue? value) ? value : arguments[1]);
        registry.Method(type, "Set(key, value)", "Sets a key in place.", arguments =>
        {
            arguments.Self<MapValue>().Set(arguments.Text(0), arguments[1]);
            return NullValue.Instance;
        });
        registry.Method(type, "Remove(key)", "Removes a key and returns the old value or null.", arguments => arguments.Self<MapValue>().Remove(arguments.Text(0)));
        registry.Method(type, "Clear()", "Removes every entry.", arguments =>
        {
            arguments.Self<MapValue>().Clear();
            return NullValue.Instance;
        });
        registry.Method(type, "Update(other)", "Merges the other map into this one in place.", arguments =>
        {
            arguments.Self<MapValue>().Update(arguments.As<MapValue>(0));
            return NullValue.Instance;
        });
        registry.Method(type, "Merge(other)", "A new map with the entries of both; the other map wins.", arguments =>
            MapValue.Of(arguments.Self<MapValue>().Entries.Concat(arguments.As<MapValue>(0).Entries)));
        registry.MethodTask(type, "SelectValues(transform)", "A new map with every value transformed by transform(value, key).", async (arguments, cancellation) =>
        {
            MapValue result = new();
            foreach (KeyValuePair<string, ScriptValue> entry in arguments.Self<MapValue>().Entries.ToList())
            {
                result.Entries[entry.Key] = await arguments.Callable(0).Invoke(CallArguments.Callback(entry.Value, new StringValue(entry.Key)), cancellation);
            }

            return result;
        });
        registry.MethodTask(type, "Where(predicate)", "A new map of the entries accepted by predicate(key, value).", async (arguments, cancellation) =>
        {
            MapValue result = new();
            foreach (KeyValuePair<string, ScriptValue> entry in arguments.Self<MapValue>().Entries.ToList())
            {
                ScriptValue verdict = await arguments.Callable(0).Invoke(CallArguments.Callback(new StringValue(entry.Key), entry.Value), cancellation);
                if (verdict is BooleanValue { Value: true })
                {
                    result.Entries[entry.Key] = entry.Value;
                }
                else if (verdict is not (BooleanValue or NullValue))
                {
                    throw ScriptException.TypeError($"A condition must be Boolean or null but is {verdict.TypeName}");
                }
            }

            return result;
        });
        registry.Method(type, "PickKeys(keys)", "A new map with only the listed keys.", arguments =>
        {
            HashSet<string> keys = Keys(arguments);
            return MapValue.Of(arguments.Self<MapValue>().Entries.Where(entry => keys.Contains(entry.Key)));
        });
        registry.Method(type, "OmitKeys(keys)", "A new map without the listed keys.", arguments =>
        {
            HashSet<string> keys = Keys(arguments);
            return MapValue.Of(arguments.Self<MapValue>().Entries.Where(entry => !keys.Contains(entry.Key)));
        });
        registry.Method(type, "Clone(deep = false)", "A copy; deep also copies nested lists, maps, sets and records.", arguments => Cloner.Clone(arguments.Receiver, arguments.Boolean(0)));
    }
}
