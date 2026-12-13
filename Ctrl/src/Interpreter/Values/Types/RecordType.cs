namespace Markwardt.ControlScript;

/// <summary>
/// A record declaration: a named shape of checked fields, callable to construct instances.
/// </summary>
internal sealed class RecordType : TypeValue
{
    /// <summary>
    /// Creates a record type.
    /// </summary>
    /// <param name="name">The record name.</param>
    /// <param name="fields">The fields in declaration order.</param>
    /// <exception cref="ScriptException">A field name is repeated or more than one field is a key.</exception>
    public RecordType(string name, IEnumerable<RecordField> fields)
    {
        Name = name;
        Fields = [.. fields];
        for (int index = 0; index < Fields.Count; index++)
        {
            if (!indexes.TryAdd(Fields[index].Name, index))
            {
                throw ScriptException.ValueError($"Record {name} declares field {Fields[index].Name} twice");
            }
        }

        if (Fields.Count(field => field.IsKey) > 1)
        {
            throw ScriptException.ValueError($"Record {name} has more than one key field");
        }
    }

    private readonly Dictionary<string, int> indexes = new(StringComparer.Ordinal);

    /// <summary>
    /// Gets what the versions of one declaration share while values of one are values of the others: a record laid out as before keeps it across a hot reload.
    /// </summary>
    public object Identity { get; private set; } = new();

    /// <summary>
    /// Gets the file and name that declare the record, or <see langword="null" /> for a built-in one.
    /// </summary>
    public string? Declaration { get; init; }

    /// <inheritdoc />
    public override string Name { get; }

    /// <summary>
    /// Gets the fields in declaration order.
    /// </summary>
    public IReadOnlyList<RecordField> Fields { get; }

    /// <summary>
    /// Gets the key field, if one is marked.
    /// </summary>
    public RecordField? KeyField => Fields.FirstOrDefault(candidate => candidate.IsKey);

    /// <inheritdoc />
    public override string TypeName => "Record";

    private string Normalize(string key)
        => key.Replace("_", string.Empty, StringComparison.Ordinal).Replace("-", string.Empty, StringComparison.Ordinal).ToLowerInvariant();

    /// <summary>
    /// Says whether values of another record type are values of this one.
    /// </summary>
    /// <param name="other">The other type.</param>
    /// <returns>Whether they are one record, perhaps as declared before and after a hot reload.</returns>
    public bool IsSameAs(RecordType other)
        => ReferenceEquals(Identity, other.Identity);

    /// <summary>
    /// Says whether another record type is what the same declaration said at some other time, so that its values can be converted by field name.
    /// </summary>
    /// <param name="earlier">The other type.</param>
    /// <returns>Whether both come from one declaration.</returns>
    public bool Succeeds(RecordType earlier)
        => Declaration is not null && earlier.Declaration == Declaration;

    /// <summary>
    /// Takes over the identity of the same record as declared before a hot reload.
    /// </summary>
    /// <param name="earlier">The earlier type, laid out alike.</param>
    public void Continue(RecordType earlier)
        => Identity = earlier.Identity;

    /// <summary>
    /// Gets the index of a field.
    /// </summary>
    /// <param name="name">The exact field name.</param>
    /// <returns>The index, or -1.</returns>
    public int IndexOf(string name)
        => indexes.GetValueOrDefault(name, -1);

    /// <summary>
    /// Gets the index of a field, throwing with the nearest name for an unknown one.
    /// </summary>
    /// <param name="name">The exact field name.</param>
    /// <returns>The index.</returns>
    /// <exception cref="ScriptException">A <c>TypeError</c> for an unknown field.</exception>
    public int RequireIndex(string name)
    {
        int index = IndexOf(name);
        return index >= 0 ? index : throw ScriptException.TypeError($"Record {Name} has no field '{name}'.{Fields.Select(field => field.Name).DidYouMean(name)}");
    }

    /// <summary>
    /// Constructs an instance from positional values (in declaration order) and named values.
    /// </summary>
    /// <param name="positional">The positional values.</param>
    /// <param name="named">The values by field name.</param>
    /// <returns>The new instance, with defaults evaluated for missing fields.</returns>
    /// <exception cref="ScriptException">A <c>ValueError</c> for a missing, unknown or repeated field and a <c>TypeError</c> for a mistyped one.</exception>
    public RecordValue Create(IReadOnlyList<ScriptValue> positional, IEnumerable<KeyValuePair<string, ScriptValue>> named)
    {
        if (positional.Count > Fields.Count)
        {
            throw ScriptException.ValueError($"Record {Name} has {Fields.Count} fields but {positional.Count} values were given");
        }

        ScriptValue?[] values = new ScriptValue?[Fields.Count];
        for (int index = 0; index < positional.Count; index++)
        {
            values[index] = positional[index];
        }

        foreach (KeyValuePair<string, ScriptValue> pair in named)
        {
            int index = indexes.GetValueOrDefault(pair.Key, -1);
            if (index < 0)
            {
                throw ScriptException.ValueError($"Record {Name} has no field '{pair.Key}'.{Fields.Select(field => field.Name).DidYouMean(pair.Key)}");
            }

            if (values[index] is not null)
            {
                throw ScriptException.ValueError($"Field {pair.Key} of {Name} is given twice");
            }

            values[index] = pair.Value;
        }

        ScriptValue[] result = new ScriptValue[Fields.Count];
        for (int index = 0; index < Fields.Count; index++)
        {
            RecordField field = Fields[index];
            ScriptValue? given = values[index];
            if (given is null)
            {
                result[index] = field.Default is null ? throw ScriptException.ValueError($"Record {Name} requires field {field.Name}") : field.Type.Coerce(field.Default());
                continue;
            }

            result[index] = CoerceField(field, given);
        }

        return new RecordValue(this, result);
    }

    /// <summary>
    /// Constructs an instance from one value per field, in declaration order, without boxing an integer, a number or a condition that passes its field's type.
    /// </summary>
    /// <param name="values">The values.</param>
    /// <returns>The new instance.</returns>
    /// <exception cref="ScriptException">A <c>TypeError</c> for a mistyped field.</exception>
    public RecordValue Create(ReadOnlySpan<Slot> values)
    {
        Slot[] result = new Slot[Fields.Count];
        for (int index = 0; index < result.Length; index++)
        {
            RecordField field = Fields[index];
            try
            {
                result[index] = field.Type.Coerce(values[index]);
            }
            catch (ScriptException exception)
            {
                throw ScriptException.TypeError($"Field {field.Name} of {Name}: {exception.Message}");
            }
        }

        return new RecordValue(this, result);
    }

    /// <summary>
    /// Constructs an instance from call arguments.
    /// </summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>The new instance.</returns>
    public RecordValue Create(CallArguments arguments)
        => Create(arguments.Positional, arguments.Named);

    /// <summary>
    /// Converts external data to an instance: keys match field names (and their former names) ignoring case, underscores and hyphens, text converts to the field types, nested values convert recursively, missing fields take their defaults and unknown keys are dropped.
    /// </summary>
    /// <param name="map">The data.</param>
    /// <returns>The new instance.</returns>
    /// <exception cref="ScriptException">A <c>ValueError</c> naming the field that is missing or cannot be converted.</exception>
    public RecordValue FromMap(MapValue map)
    {
        Dictionary<string, ScriptValue> lookup = new(StringComparer.Ordinal);
        foreach (KeyValuePair<string, ScriptValue> entry in map.Entries)
        {
            lookup.TryAdd(Normalize(entry.Key), entry.Value);
        }

        ScriptValue[] values = new ScriptValue[Fields.Count];
        for (int index = 0; index < Fields.Count; index++)
        {
            RecordField field = Fields[index];
            ScriptValue? found = null;
            foreach (string candidate in field.FormerlyNames.Prepend(field.Name))
            {
                if (lookup.TryGetValue(Normalize(candidate), out ScriptValue? match))
                {
                    found = match;
                    break;
                }
            }

            if (found is null)
            {
                values[index] = field.Default is null ? throw ScriptException.ValueError($"Field {field.Name} of {Name} is missing") : field.Type.Coerce(field.Default());
                continue;
            }

            try
            {
                values[index] = field.Type.FromExternal(found);
            }
            catch (ScriptException exception)
            {
                throw ScriptException.ValueError($"Field {field.Name} of {Name} cannot be converted: {exception.Message}");
            }
        }

        return new RecordValue(this, values);
    }

    /// <summary>
    /// Converts a value to an instance: a record of this type is returned as is, a map goes through <see cref="FromMap(MapValue)"/>.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The instance.</returns>
    /// <exception cref="ScriptException">A <c>TypeError</c> for other values.</exception>
    public RecordValue FromValue(ScriptValue value)
        => value switch
        {
            RecordValue record when record.Type.IsSameAs(this) => record,
            RecordValue earlier when Succeeds(earlier.Type) => FromMap(earlier.ToMap()),
            MapValue map => FromMap(map),
            _ => throw ScriptException.TypeError($"Cannot convert {value.TypeName} to {Name}"),
        };

    /// <inheritdoc />
    public override ScriptValue GetMember(string name)
        => name switch
        {
            "Fields" => new FunctionValue(new NativeCallable($"{Name}.Fields", (_, _) => ValueTask.FromResult<ScriptValue>(ListValue.Of(Fields.Select(field => new TextValue(field.Name)))))),
            "FromMap" => new FunctionValue(new NativeCallable($"{Name}.FromMap", (arguments, _) => ValueTask.FromResult<ScriptValue>(FromValue(arguments.Positional.Count > 0 ? arguments.Positional[0] : NullValue.Instance)))),
            "FromJson" => new FunctionValue(new NativeCallable($"{Name}.FromJson", FromJson)),
            _ => throw ScriptException.TypeError($"Record {Name} has no member '{name}'.{new[] { "Fields", "FromMap", "FromJson" }.DidYouMean(name)}"),
        };

    private ScriptValue CoerceField(RecordField field, ScriptValue value)
    {
        try
        {
            return field.Type.Coerce(value);
        }
        catch (ScriptException exception)
        {
            throw ScriptException.TypeError($"Field {field.Name} of {Name}: {exception.Message}");
        }
    }

    private ValueTask<ScriptValue> FromJson(CallArguments arguments, CancellationToken cancellation = default)
    {
        if (arguments.Positional.Count == 0 || arguments.Positional[0] is not TextValue text)
        {
            throw ScriptException.TypeError($"{Name}.FromJson expects text");
        }

        return ValueTask.FromResult<ScriptValue>(FromValue(new JsonFormat().Parse(text.Text)));
    }
}
