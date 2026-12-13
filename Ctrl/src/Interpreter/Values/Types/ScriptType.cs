namespace Markwardt.ControlScript;

/// <summary>
/// A resolved type annotation: it tests values (<c>is</c>, annotation checks) and converts them (annotation coercion and external data conversion).
/// </summary>
internal sealed class ScriptType
{
    /// <summary>
    /// The <c>Any</c> type.
    /// </summary>
    public static readonly ScriptType Any = new(ScriptTypeKind.Any, "Any");

    private static readonly Dictionary<string, ScriptTypeKind> primitives = new(StringComparer.Ordinal)
    {
        ["Any"] = ScriptTypeKind.Any,
        ["Null"] = ScriptTypeKind.Null,
        ["Condition"] = ScriptTypeKind.Condition,
        ["Integer"] = ScriptTypeKind.Integer,
        ["Number"] = ScriptTypeKind.Number,
        ["Text"] = ScriptTypeKind.Text,
        ["Color"] = ScriptTypeKind.Color,
        ["Duration"] = ScriptTypeKind.Duration,
        ["Percent"] = ScriptTypeKind.Percent,
        ["List"] = ScriptTypeKind.List,
        ["Map"] = ScriptTypeKind.Map,
        ["Bytes"] = ScriptTypeKind.Bytes,
        ["Set"] = ScriptTypeKind.Set,
        ["Range"] = ScriptTypeKind.Range,
        ["Function"] = ScriptTypeKind.Function,
        ["Command"] = ScriptTypeKind.Command,
        ["Error"] = ScriptTypeKind.Error,
    };

    /// <summary>
    /// Looks up a built-in type by its annotation name (<c>Integer</c>, <c>Number</c>, <c>List</c>, ...).
    /// </summary>
    /// <param name="name">The type name.</param>
    /// <returns>The type, or <see langword="null" /> for a name that is not built in.</returns>
    public static ScriptType? FromName(string name)
        => primitives.TryGetValue(name, out ScriptTypeKind kind) ? (kind == ScriptTypeKind.Any ? Any : new ScriptType(kind, name)) : null;

    /// <summary>
    /// Creates <c>List&lt;T&gt;</c>.
    /// </summary>
    /// <param name="element">The element type.</param>
    /// <returns>The type.</returns>
    public static ScriptType ListOf(ScriptType element)
        => new(ScriptTypeKind.List, "List", element);

    /// <summary>
    /// Creates <c>Map&lt;T&gt;</c>.
    /// </summary>
    /// <param name="element">The value type.</param>
    /// <returns>The type.</returns>
    public static ScriptType MapOf(ScriptType element)
        => new(ScriptTypeKind.Map, "Map", element);

    /// <summary>
    /// Creates <c>T?</c>.
    /// </summary>
    /// <param name="inner">The inner type.</param>
    /// <returns>The type.</returns>
    public static ScriptType NullableOf(ScriptType inner)
        => new(ScriptTypeKind.Nullable, "Nullable", inner);

    /// <summary>
    /// Creates <c>T | U</c>.
    /// </summary>
    /// <param name="members">The alternatives.</param>
    /// <returns>The type.</returns>
    public static ScriptType UnionOf(IEnumerable<ScriptType> members)
        => new(ScriptTypeKind.Union, "Union", members: [.. members]);

    /// <summary>
    /// Creates a function type with a signature, such as <c>Function(Text) -&gt; Condition</c>.
    /// </summary>
    /// <param name="signature">What a caller passes and gets back.</param>
    /// <returns>The type.</returns>
    public static ScriptType FunctionOf(FunctionSignature signature)
        => new(ScriptTypeKind.Function, "Function", signature: signature);

    /// <summary>
    /// Creates the type of an enumeration.
    /// </summary>
    /// <param name="enumeration">The enumeration.</param>
    /// <returns>The type.</returns>
    public static ScriptType ForEnumeration(EnumerationType enumeration)
        => new(ScriptTypeKind.Enumeration, enumeration.Name, enumeration: enumeration);

    /// <summary>
    /// Creates the type of a record.
    /// </summary>
    /// <param name="name">The record name.</param>
    /// <param name="record">Resolves the record type, called when first needed.</param>
    /// <returns>The type.</returns>
    public static ScriptType ForRecord(string name, Func<RecordType> record)
        => new(ScriptTypeKind.Record, name, record: record);

    /// <summary>
    /// Creates the type of a handle such as <c>Window</c>.
    /// </summary>
    /// <param name="name">The handle type name.</param>
    /// <returns>The type.</returns>
    public static ScriptType ForHandle(string name)
        => new(ScriptTypeKind.Handle, name);

    private ScriptType(ScriptTypeKind kind, string name, ScriptType? element = null, IReadOnlyList<ScriptType>? members = null, EnumerationType? enumeration = null, Func<RecordType>? record = null, FunctionSignature? signature = null)
    {
        Signature = signature;
        Kind = kind;
        Name = name;
        Element = element;
        Members = members ?? [];
        Enumeration = enumeration;
        this.record = record;
    }

    private readonly Func<RecordType>? record;

    /// <summary>
    /// Gets the shape.
    /// </summary>
    public ScriptTypeKind Kind { get; }

    /// <summary>
    /// Gets the name of the type, or of its base for <c>List&lt;T&gt;</c>.
    /// </summary>
    public string Name { get; }

    /// <summary>
    /// Gets the element type of a list or map, the inner type of a nullable, or <see langword="null" />.
    /// </summary>
    public ScriptType? Element { get; }

    /// <summary>
    /// Gets the alternatives of a union.
    /// </summary>
    public IReadOnlyList<ScriptType> Members { get; }

    /// <summary>
    /// Gets the enumeration of an enumeration type.
    /// </summary>
    public EnumerationType? Enumeration { get; }

    /// <summary>
    /// Gets the record type of a record type, resolved on demand so records can refer to each other.
    /// </summary>
    public RecordType? Record => record?.Invoke();

    /// <summary>
    /// Gets the signature of a function type, or <see langword="null" />; plain <c>Function</c> has none.
    /// </summary>
    public FunctionSignature? Signature { get; }

    /// <summary>
    /// Gets the signature this type offers a callback, looking through nullable and union forms, or <see langword="null" />.
    /// </summary>
    public FunctionSignature? CallbackSignature => Kind switch
    {
        ScriptTypeKind.Nullable => Element!.CallbackSignature,
        ScriptTypeKind.Union => Members.Select(member => member.CallbackSignature).FirstOrDefault(signature => signature is not null),
        _ => Signature,
    };

    /// <summary>
    /// Gets whether the type names an enumeration anywhere a value of it could be written.
    /// </summary>
    public bool MentionsEnumeration => Kind == ScriptTypeKind.Enumeration || Element?.MentionsEnumeration == true || Members.Any(member => member.MentionsEnumeration);

    /// <summary>
    /// Tests a value against the type without converting it.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>Whether the value is of the type (<c>Integer</c> is not accepted for <c>Number</c> here).</returns>
    public bool Matches(ScriptValue value)
    {
        ScriptException.EnsureStack();
        return Kind switch
        {
            ScriptTypeKind.Any => true,
            ScriptTypeKind.Null => value is NullValue,
            ScriptTypeKind.Condition => value is ConditionValue,
            ScriptTypeKind.Integer => value is IntegerValue,
            ScriptTypeKind.Number => value is NumberValue,
            ScriptTypeKind.Text => value is TextValue,
            ScriptTypeKind.Color => value is ColorValue,
            ScriptTypeKind.Duration => value is DurationValue,
            ScriptTypeKind.Percent => value is PercentValue,
            ScriptTypeKind.List => value is ListValue list && (Element is null || list.Items.All(Element.Matches)),
            ScriptTypeKind.Map => value is MapValue map && (Element is null || map.Entries.Values.All(Element.Matches)),
            ScriptTypeKind.Bytes => value is BytesValue,
            ScriptTypeKind.Set => value is SetValue,
            ScriptTypeKind.Range => value is RangeValue,
            ScriptTypeKind.Function => value is FunctionValue function && (Signature is null || Signature.Accepts(function.Callable)),
            ScriptTypeKind.Command => value is CommandValue,
            ScriptTypeKind.Error => value is ErrorValue,
            ScriptTypeKind.Enumeration => value is EnumerationMember member && ReferenceEquals(member.Type, Enumeration),
            ScriptTypeKind.Record => value is RecordValue instance && instance.Type.IsSameAs(Record!),
            ScriptTypeKind.Handle => value is HandleValue handle && handle.TypeName == Name,
            ScriptTypeKind.Nullable => value is NullValue || Element!.Matches(value),
            ScriptTypeKind.Union => Members.Any(member => member.Matches(value)),
            _ => false,
        };
    }

    /// <summary>
    /// Checks and converts a value for an annotated boundary (a binding, parameter, assignment or return): an <c>Integer</c> becomes a <c>Number</c> where a <c>Number</c> is annotated, nothing else is converted.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The value to store.</returns>
    /// <exception cref="ScriptException">A <c>TypeError</c> when the value does not match.</exception>
    public ScriptValue Coerce(ScriptValue value)
        => Convert(value, false);

    /// <summary>
    /// Checks and converts a value held in a slot, the way <see cref="Coerce(ScriptValue)"/> does, without boxing it when it is an integer, a number or a condition that passes.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The value to store.</returns>
    /// <exception cref="ScriptException">A <c>TypeError</c> when the value does not match.</exception>
    public Slot Coerce(Slot value)
        => TryCoerce(value, out Slot result) ? result : Slot.From(Coerce(value.IsEmpty ? NullValue.Instance : value.Value!));

    /// <summary>
    /// Passes or converts a value held in a slot when that needs no boxing: anything for <c>Any</c>, an integer, number or condition for its own type, and an integer for <c>Number</c>.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <param name="result">The value to store, when this returns <see langword="true" />.</param>
    /// <returns>Whether the value was settled; when not, it has to be boxed and given to <see cref="Coerce(ScriptValue)"/>.</returns>
    public bool TryCoerce(Slot value, out Slot result)
    {
        result = value;
        switch (Kind)
        {
            case ScriptTypeKind.Any:
                return true;
            case ScriptTypeKind.Integer when value.IsInteger:
            case ScriptTypeKind.Number when value.IsNumber:
            case ScriptTypeKind.Condition when value.IsCondition:
                return true;
            case ScriptTypeKind.Number when value.IsInteger:
                result = Slot.FromNumber(value.Integer);
                return true;
            case ScriptTypeKind.Nullable when value.IsPrimitive:
                return Element!.TryCoerce(value, out result);
            default:
                return false;
        }
    }

    /// <summary>
    /// Converts external data (Json, Csv, storage, form data) to the type: text becomes numbers, booleans, durations, colors and enumeration members by name, numbers become durations in milliseconds, maps become records, and lists and maps convert recursively.
    /// </summary>
    /// <param name="value">The external value.</param>
    /// <returns>The converted value.</returns>
    /// <exception cref="ScriptException">The value cannot be converted.</exception>
    public ScriptValue FromExternal(ScriptValue value)
        => Convert(value, true);

    /// <summary>
    /// Describes the type as an annotation.
    /// </summary>
    /// <returns>The annotation text.</returns>
    public string Describe()
        => Kind switch
        {
            ScriptTypeKind.List or ScriptTypeKind.Map => Element is null ? Name : $"{Name}<{Element.Describe()}>",
            ScriptTypeKind.Nullable => Element!.Signature?.ReturnType is null ? $"{Element.Describe()}?" : $"({Element.Describe()})?",
            ScriptTypeKind.Union => string.Join(" | ", Members.Select(member => member.Describe())),
            ScriptTypeKind.Function => Signature?.Describe() ?? Name,
            _ => Name,
        };

    private ScriptValue Convert(ScriptValue value, bool external)
    {
        ScriptException.EnsureStack();
        switch (Kind)
        {
            case ScriptTypeKind.Any:
                return value;
            case ScriptTypeKind.Nullable:
                return value is NullValue ? value : Element!.Convert(value, external);
            case ScriptTypeKind.Union:
                return ConvertUnion(value, external);
            case ScriptTypeKind.Function when Signature is not null && value is FunctionValue function:
                return Signature.Accepts(function.Callable)
                    ? Signature.Bind(function)
                    : throw ScriptException.TypeError($"Expected {Describe()} but the function '{function.Callable.Name}' requires {function.Callable.RequiredArgumentCount} parameters and the type passes {Signature.Parameters.Count}");
            case ScriptTypeKind.Condition when external && value is TextValue text:
                return bool.TryParse(text.Text.Trim(), out bool flag) ? ConditionValue.Of(flag) : throw Mismatch(value);
            case ScriptTypeKind.Integer when external:
                return ToInteger(value);
            case ScriptTypeKind.Number when value is IntegerValue integer:
                return new NumberValue(integer.Value);
            case ScriptTypeKind.Number when external && value is TextValue number:
                return double.TryParse(number.Text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed) && double.IsFinite(parsed) ? new NumberValue(parsed) : throw Mismatch(value);
            case ScriptTypeKind.Color when external && value is TextValue colorText:
                return ColorValue.TryParse(colorText.Text.Trim(), out ColorValue? color) ? color : throw Mismatch(value);
            case ScriptTypeKind.Duration when external:
                return value switch
                {
                    TextValue durationText when DurationValue.TryParse(durationText.Text, out DurationValue? duration) => duration,
                    IntegerValue milliseconds => DurationValue.FromNanoseconds((double)milliseconds.Value * 1_000_000),
                    NumberValue milliseconds => DurationValue.FromNanoseconds(milliseconds.Value * 1_000_000),
                    _ when Matches(value) => value,
                    _ => throw Mismatch(value),
                };
            case ScriptTypeKind.Enumeration when external && value is TextValue memberName:
                return Enumeration!.Parse(memberName.Text);
            case ScriptTypeKind.Record when external && value is MapValue map:
                return Record!.FromMap(map);
            case ScriptTypeKind.Record when external && value is RecordValue earlier && Record!.Succeeds(earlier.Type):
                return Record!.FromValue(earlier);
            case ScriptTypeKind.List when Element is not null && value is ListValue list:
                return ConvertList(list, external);
            case ScriptTypeKind.Map when Element is not null && value is MapValue entries:
                return ConvertMap(entries, external);
            default:
                return Matches(value) ? value : throw Mismatch(value);
        }
    }

    private ScriptValue ToInteger(ScriptValue value)
        => value switch
        {
            IntegerValue => value,
            NumberValue number when number.Value == Math.Floor(number.Value) && Math.Abs(number.Value) < 9.2e18 => new IntegerValue((long)number.Value),
            TextValue text when long.TryParse(text.Text.Trim(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long parsed) => new IntegerValue(parsed),
            _ => throw Mismatch(value),
        };

    private ScriptValue ConvertUnion(ScriptValue value, bool external)
    {
        foreach (ScriptType member in Members)
        {
            if (member.Matches(value))
            {
                return member.CallbackSignature is null ? value : member.Convert(value, external);
            }
        }

        foreach (ScriptType member in Members)
        {
            try
            {
                return member.Convert(value, external);
            }
            catch (ScriptException)
            {
            }
        }

        throw Mismatch(value);
    }

    private ScriptValue ConvertList(ListValue list, bool external)
    {
        if (external)
        {
            return ListValue.Of(list.Items.Select(item => Element!.Convert(item, true)));
        }

        for (int index = 0; index < list.Items.Count; index++)
        {
            ScriptValue converted = Element!.Convert(list.Items[index], false);
            if (Element.CallbackSignature is not null && !ReferenceEquals(converted, list.Items[index]))
            {
                list.Items[index] = converted;
            }
        }

        return list;
    }

    private ScriptValue ConvertMap(MapValue map, bool external)
    {
        if (!external)
        {
            foreach (ScriptValue item in map.Entries.Values)
            {
                Element!.Convert(item, false);
            }

            return map;
        }

        return MapValue.Of(map.Entries.Select(entry => new KeyValuePair<string, ScriptValue>(entry.Key, Element!.Convert(entry.Value, true))));
    }

    private ScriptException Mismatch(ScriptValue value)
        => ScriptException.TypeError($"Expected {Describe()} but got {value.TypeName}: {value.Describe()}");
}
