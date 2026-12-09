namespace Markwardt.ControlScript;

/// <summary>
/// The operators and value-level operations of the language: arithmetic, comparison, membership, type tests, ranges, indexing, member access, iteration, spreading, destructuring and conversions.
/// </summary>
internal interface IValueOperations
{
    /// <summary>
    /// Evaluates a condition: <see cref="BooleanValue"/> is itself, null is false.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The truth value.</returns>
    /// <exception cref="ScriptException">A <c>TypeError</c> for any other type.</exception>
    bool IsTrue(ScriptValue value);

    /// <summary>
    /// Evaluates <c>+</c>.
    /// </summary>
    /// <param name="left">The left operand.</param>
    /// <param name="right">The right operand.</param>
    /// <returns>The sum or concatenation.</returns>
    ScriptValue Add(ScriptValue left, ScriptValue right);

    /// <summary>
    /// Evaluates <c>-</c>.
    /// </summary>
    /// <param name="left">The left operand.</param>
    /// <param name="right">The right operand.</param>
    /// <returns>The difference.</returns>
    ScriptValue Subtract(ScriptValue left, ScriptValue right);

    /// <summary>
    /// Evaluates <c>*</c>.
    /// </summary>
    /// <param name="left">The left operand.</param>
    /// <param name="right">The right operand.</param>
    /// <returns>The product.</returns>
    ScriptValue Multiply(ScriptValue left, ScriptValue right);

    /// <summary>
    /// Evaluates <c>/</c>, which always yields a float (a duration divided by a number is a duration).
    /// </summary>
    /// <param name="left">The dividend.</param>
    /// <param name="right">The divisor.</param>
    /// <returns>The quotient.</returns>
    ScriptValue Divide(ScriptValue left, ScriptValue right);

    /// <summary>
    /// Evaluates <c>%</c>, whose result follows the sign of the divisor.
    /// </summary>
    /// <param name="left">The dividend.</param>
    /// <param name="right">The divisor.</param>
    /// <returns>The remainder.</returns>
    ScriptValue Remainder(ScriptValue left, ScriptValue right);

    /// <summary>
    /// Evaluates <c>**</c>.
    /// </summary>
    /// <param name="left">The base.</param>
    /// <param name="right">The exponent.</param>
    /// <returns>The power.</returns>
    ScriptValue Power(ScriptValue left, ScriptValue right);

    /// <summary>
    /// Evaluates unary <c>-</c>.
    /// </summary>
    /// <param name="value">The operand.</param>
    /// <returns>The negation.</returns>
    ScriptValue Negate(ScriptValue value);

    /// <summary>
    /// Evaluates <c>==</c>.
    /// </summary>
    /// <param name="left">The left operand.</param>
    /// <param name="right">The right operand.</param>
    /// <returns>Whether the values are equal.</returns>
    bool Equal(ScriptValue left, ScriptValue right);

    /// <summary>
    /// Orders two values as <c>&lt;</c> does.
    /// </summary>
    /// <param name="left">The left operand.</param>
    /// <param name="right">The right operand.</param>
    /// <returns>A negative, zero or positive number, or <see langword="null" /> when unordered (a NaN).</returns>
    /// <exception cref="ScriptException">A <c>TypeError</c> when the types cannot be compared.</exception>
    int? Compare(ScriptValue left, ScriptValue right);

    /// <summary>
    /// Orders two values for sorting: unordered pairs compare as equal.
    /// </summary>
    /// <param name="left">The left operand.</param>
    /// <param name="right">The right operand.</param>
    /// <returns>A negative, zero or positive number.</returns>
    int CompareForSort(ScriptValue left, ScriptValue right);

    /// <summary>
    /// Evaluates <c>&lt;</c>.
    /// </summary>
    /// <param name="left">The left operand.</param>
    /// <param name="right">The right operand.</param>
    /// <returns>The result.</returns>
    bool Less(ScriptValue left, ScriptValue right);

    /// <summary>
    /// Evaluates <c>&lt;=</c>.
    /// </summary>
    /// <param name="left">The left operand.</param>
    /// <param name="right">The right operand.</param>
    /// <returns>The result.</returns>
    bool LessOrEqual(ScriptValue left, ScriptValue right);

    /// <summary>
    /// Evaluates <c>&gt;</c>.
    /// </summary>
    /// <param name="left">The left operand.</param>
    /// <param name="right">The right operand.</param>
    /// <returns>The result.</returns>
    bool Greater(ScriptValue left, ScriptValue right);

    /// <summary>
    /// Evaluates <c>&gt;=</c>.
    /// </summary>
    /// <param name="left">The left operand.</param>
    /// <param name="right">The right operand.</param>
    /// <returns>The result.</returns>
    bool GreaterOrEqual(ScriptValue left, ScriptValue right);

    /// <summary>
    /// Evaluates <c>item in container</c> for lists, maps (keys), strings (substrings), sets, ranges and bytes.
    /// </summary>
    /// <param name="item">The item or key.</param>
    /// <param name="container">The container.</param>
    /// <returns>Whether the container holds the item.</returns>
    bool Contains(ScriptValue item, ScriptValue container);

    /// <summary>
    /// Evaluates <c>value is Type</c> for a resolved type.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <param name="type">The type.</param>
    /// <returns>Whether the value is of the type.</returns>
    bool IsType(ScriptValue value, ScriptType type);

    /// <summary>
    /// Evaluates <c>value is Name</c> for a type written as a name: a built-in type, or the name of an enumeration, record or handle.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <param name="typeName">The type name.</param>
    /// <returns>Whether the value is of the type.</returns>
    bool IsType(ScriptValue value, string typeName);

    /// <summary>
    /// Builds <c>start..end</c> or <c>start..=end</c>; either end may be null for an open range.
    /// </summary>
    /// <param name="start">The start, an integer or null.</param>
    /// <param name="end">The end, an integer or null.</param>
    /// <param name="isInclusive">Whether the end is part of the range.</param>
    /// <returns>The range.</returns>
    RangeValue MakeRange(ScriptValue start, ScriptValue end, bool isInclusive);

    /// <summary>
    /// Evaluates <c>target[index]</c>; a range index slices lists, strings and bytes.
    /// </summary>
    /// <param name="target">The indexed value.</param>
    /// <param name="index">The index, key or range.</param>
    /// <returns>The item or slice (null for a missing map key).</returns>
    ScriptValue Index(ScriptValue target, ScriptValue index);

    /// <summary>
    /// Assigns <c>target[index] = value</c> for lists and maps.
    /// </summary>
    /// <param name="target">The indexed value.</param>
    /// <param name="index">The index or key.</param>
    /// <param name="value">The new value.</param>
    void SetIndex(ScriptValue target, ScriptValue index, ScriptValue value);

    /// <summary>
    /// Reads <c>target.name</c>: a record field, a built-in property, a bound method as a function value, or a map entry (null when missing). Built-in members take precedence over map keys.
    /// </summary>
    /// <param name="target">The receiver.</param>
    /// <param name="name">The member name.</param>
    /// <returns>The value.</returns>
    ScriptValue GetMember(ScriptValue target, string name);

    /// <summary>
    /// Assigns <c>target.name = value</c> for records (type checked) and maps.
    /// </summary>
    /// <param name="target">The receiver.</param>
    /// <param name="name">The member name.</param>
    /// <param name="value">The new value.</param>
    void SetMember(ScriptValue target, string name, ScriptValue value);

    /// <summary>
    /// Finds the built-in method a receiver has.
    /// </summary>
    /// <param name="receiver">The receiver.</param>
    /// <param name="name">The method name.</param>
    /// <returns>The method, or <see langword="null" />.</returns>
    BuiltinFunction? FindMethod(ScriptValue receiver, string name);

    /// <summary>
    /// Calls <c>receiver.name(arguments)</c>: a built-in method, or a function stored in a map entry.
    /// </summary>
    /// <param name="receiver">The receiver.</param>
    /// <param name="name">The method name.</param>
    /// <param name="arguments">The arguments.</param>
    /// <param name="cancellation">Cancels a suspended call.</param>
    /// <returns>The result.</returns>
    ValueTask<ScriptValue> CallMethod(ScriptValue receiver, string name, CallArguments arguments, CancellationToken cancellation = default);

    /// <summary>
    /// Calls a value: a function, or a record type (which constructs an instance).
    /// </summary>
    /// <param name="callee">The called value.</param>
    /// <param name="arguments">The arguments.</param>
    /// <param name="cancellation">Cancels a suspended call.</param>
    /// <returns>The result.</returns>
    ValueTask<ScriptValue> Call(ScriptValue callee, CallArguments arguments, CancellationToken cancellation = default);

    /// <summary>
    /// Enumerates what a <c>for</c> loop or a list spread visits: lists (live), ranges, strings (by scalar), maps (a snapshot of <c>[key, value]</c> pairs), sets (a snapshot) and bytes.
    /// </summary>
    /// <param name="value">The iterated value.</param>
    /// <returns>The items.</returns>
    IEnumerable<ScriptValue> Iterate(ScriptValue value);

    /// <summary>
    /// Enumerates the entries a map spread (<c>Map(...value)</c>) contributes: a map's entries or a record's fields.
    /// </summary>
    /// <param name="value">The spread value.</param>
    /// <returns>The key and value pairs.</returns>
    IEnumerable<KeyValuePair<string, ScriptValue>> SpreadMap(ScriptValue value);

    /// <summary>
    /// Destructures a list: missing elements bind null.
    /// </summary>
    /// <param name="value">The destructured value.</param>
    /// <param name="count">The number of leading elements bound.</param>
    /// <param name="hasRest">Whether a <c>...rest</c> element follows.</param>
    /// <returns>The leading elements and the rest list (empty when there is no rest element or nothing remains).</returns>
    (IReadOnlyList<ScriptValue> Items, ListValue Remaining) DestructureList(ScriptValue value, int count, bool hasRest);

    /// <summary>
    /// Destructures a map or record by keys: missing keys bind null.
    /// </summary>
    /// <param name="value">The destructured value.</param>
    /// <param name="keys">The keys, in order.</param>
    /// <returns>The values of the keys and the map of every other entry.</returns>
    (IReadOnlyList<ScriptValue> Values, MapValue Remaining) DestructureMap(ScriptValue value, IReadOnlyList<string> keys);

    /// <summary>
    /// Converts like the global <c>ToInteger</c>: strings (invariant culture), floats (truncating) and booleans.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <param name="fallback">The result for a value that cannot be converted, or <see langword="null" /> to throw <c>ValueError</c>.</param>
    /// <returns>An integer, or the fallback.</returns>
    ScriptValue ToInteger(ScriptValue value, ScriptValue? fallback = null);

    /// <summary>
    /// Converts like the global <c>ToFloat</c>: strings (invariant culture, no NaN or Infinity), integers, booleans and percents (as their ratio).
    /// </summary>
    /// <param name="value">The value.</param>
    /// <param name="fallback">The result for a value that cannot be converted, or <see langword="null" /> to throw <c>ValueError</c>.</param>
    /// <returns>A float, or the fallback.</returns>
    ScriptValue ToFloat(ScriptValue value, ScriptValue? fallback = null);

    /// <summary>
    /// Checks that a value can be serialized to Json (and copied across instances) and finds the first problem.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>A description of the first offending value, or <see langword="null" /> when it is compatible.</returns>
    string? FindJsonProblem(ScriptValue value);

    /// <summary>
    /// Copies a JSON-compatible value deeply, as values crossing an instance boundary are.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The copy.</returns>
    /// <exception cref="ScriptException">A <c>TypeError</c> for a function, handle or cyclic value.</exception>
    ScriptValue CopyJsonCompatible(ScriptValue value);
}

/// <summary>
/// The default operations.
/// </summary>
/// <param name="registry">The registry that supplies built-in properties and methods.</param>
internal sealed class ValueOperations(IBuiltinRegistry registry) : IValueOperations
{
    private ScriptValue Copy(ScriptValue value)
        => value switch
        {
            ListValue list => ListValue.Of(list.Items.Select(Copy)),
            MapValue map => MapValue.Of(map.Entries.Select(entry => new KeyValuePair<string, ScriptValue>(entry.Key, Copy(entry.Value)))),
            RecordValue record => new RecordValue(record.Type, [.. Enumerable.Range(0, record.Type.Fields.Count).Select(index => Copy(record.GetAt(index)))]),
            _ => value,
        };

    private bool IsNumeric(ScriptValue value)
        => value is IntegerValue or FloatValue or PercentValue;

    private double ToDouble(ScriptValue value)
        => value switch
        {
            IntegerValue integer => integer.Value,
            FloatValue number => number.Value,
            PercentValue percent => percent.Ratio,
            _ => throw ScriptException.TypeError($"{value.TypeName} is not a number"),
        };

    private ScriptException DivisionByZero()
        => ScriptException.ArithmeticError("Division by zero");

    private ScriptException Unsupported(string symbol, ScriptValue left, ScriptValue right)
        => ScriptException.TypeError($"Cannot apply '{symbol}' to {left.TypeName} and {right.TypeName}");

    private ScriptException NoMember(ScriptValue target, string name, IEnumerable<string> candidates)
        => ScriptException.TypeError($"{target.TypeName} has no member '{name}'.{candidates.DidYouMean(name)}");

    private DurationValue Duration(Func<long> compute)
    {
        try
        {
            return new DurationValue(compute());
        }
        catch (OverflowException)
        {
            throw ScriptException.ArithmeticError("Duration overflow");
        }
    }

    private DurationValue ScaleDuration(DurationValue duration, double factor)
        => DurationValue.FromNanoseconds(duration.Nanoseconds * factor);

    private ScriptValue Numeric(ScriptValue left, ScriptValue right, string symbol, Func<long, long, long> integers, Func<double, double, double> floats)
    {
        if (left is IntegerValue first && right is IntegerValue second)
        {
            try
            {
                return new IntegerValue(integers(first.Value, second.Value));
            }
            catch (OverflowException)
            {
                throw ScriptException.ArithmeticError("Integer overflow");
            }
        }

        if (!IsNumeric(left) || !IsNumeric(right))
        {
            throw Unsupported(symbol, left, right);
        }

        return new FloatValue(floats(ToDouble(left), ToDouble(right)));
    }

    private int CompareScalars(string first, string second)
    {
        int length = Math.Min(first.Length, second.Length);
        for (int index = 0; index < length; index++)
        {
            char a = first[index];
            char b = second[index];
            if (a == b)
            {
                continue;
            }

            if (char.IsSurrogate(a) != char.IsSurrogate(b))
            {
                return char.IsSurrogate(a) ? 1 : -1;
            }

            return a < b ? -1 : 1;
        }

        return first.Length.CompareTo(second.Length);
    }

    private long? RangeEnd(ScriptValue value, string role)
        => value switch
        {
            IntegerValue integer => integer.Value,
            NullValue => null,
            _ => throw ScriptException.TypeError($"A range {role} must be an Integer but is {value.TypeName}"),
        };

    private (int Start, int Count) ResolveSlice(RangeValue range, int length)
        => range.Step == 1 ? range.Resolve(length) : throw ScriptException.ValueError("A slice needs a range with step 1");

    private int Position(ScriptValue index, int length, string kind)
    {
        if (index is not IntegerValue integer)
        {
            throw ScriptException.TypeError($"A {kind} is indexed by Integer but the index is {index.TypeName}");
        }

        long position = integer.Value < 0 ? integer.Value + length : integer.Value;
        return position >= 0 && position < length ? (int)position : throw ScriptException.IndexError($"Index {integer.Value} is out of range for a {kind} of length {length}");
    }

    private IEnumerable<ScriptValue> IterateList(ListValue list)
    {
        for (int index = 0; index < list.Count; index++)
        {
            yield return list[index];
        }
    }

    /// <inheritdoc />
    public bool IsTrue(ScriptValue value)
        => value switch
        {
            BooleanValue boolean => boolean.Value,
            NullValue => false,
            _ => throw ScriptException.TypeError($"A condition must be Boolean or null but is {value.TypeName}"),
        };

    /// <inheritdoc />
    public ScriptValue Add(ScriptValue left, ScriptValue right)
    {
        switch (left, right)
        {
            case (StringValue first, StringValue second):
                return new StringValue(first.Text + second.Text);
            case (ListValue first, ListValue second):
                return ListValue.Of(first.Items.Concat(second.Items));
            case (DurationValue first, DurationValue second):
                return Duration(() => checked(first.Nanoseconds + second.Nanoseconds));
            case (PercentValue first, PercentValue second):
                return new PercentValue(first.Value + second.Value);
            case (StringValue, _) or (_, StringValue):
                throw ScriptException.TypeError($"Cannot add {left.TypeName} and {right.TypeName}; convert with ToString");
            default:
                return Numeric(left, right, "+", (a, b) => checked(a + b), (a, b) => a + b);
        }
    }

    /// <inheritdoc />
    public ScriptValue Subtract(ScriptValue left, ScriptValue right)
    {
        switch (left, right)
        {
            case (DurationValue first, DurationValue second):
                return Duration(() => checked(first.Nanoseconds - second.Nanoseconds));
            case (PercentValue first, PercentValue second):
                return new PercentValue(first.Value - second.Value);
            default:
                return Numeric(left, right, "-", (a, b) => checked(a - b), (a, b) => a - b);
        }
    }

    /// <inheritdoc />
    public ScriptValue Multiply(ScriptValue left, ScriptValue right)
    {
        switch (left, right)
        {
            case (DurationValue duration, _) when IsNumeric(right):
                return ScaleDuration(duration, ToDouble(right));
            case (_, DurationValue duration) when IsNumeric(left):
                return ScaleDuration(duration, ToDouble(left));
            case (PercentValue first, PercentValue second):
                return new PercentValue(first.Value * second.Ratio);
            default:
                return Numeric(left, right, "*", (a, b) => checked(a * b), (a, b) => a * b);
        }
    }

    /// <inheritdoc />
    public ScriptValue Divide(ScriptValue left, ScriptValue right)
    {
        switch (left, right)
        {
            case (DurationValue first, DurationValue second):
                return second.Nanoseconds == 0 ? throw DivisionByZero() : new FloatValue((double)first.Nanoseconds / second.Nanoseconds);
            case (DurationValue duration, _) when IsNumeric(right):
                return ToDouble(right) == 0 ? throw DivisionByZero() : DurationValue.FromNanoseconds(duration.Nanoseconds / ToDouble(right));
            case (PercentValue first, PercentValue second):
                return second.Value == 0 ? throw DivisionByZero() : new FloatValue(first.Value / second.Value);
            default:
                if (!IsNumeric(left) || !IsNumeric(right))
                {
                    throw Unsupported("/", left, right);
                }

                double divisor = ToDouble(right);
                return divisor == 0 ? throw DivisionByZero() : new FloatValue(ToDouble(left) / divisor);
        }
    }

    /// <inheritdoc />
    public ScriptValue Remainder(ScriptValue left, ScriptValue right)
    {
        if (left is IntegerValue first && right is IntegerValue second)
        {
            if (second.Value == 0)
            {
                throw DivisionByZero();
            }

            if (second.Value == -1)
            {
                return new IntegerValue(0);
            }

            long remainder = first.Value % second.Value;
            return new IntegerValue(remainder != 0 && (remainder < 0) != (second.Value < 0) ? remainder + second.Value : remainder);
        }

        if (!IsNumeric(left) || !IsNumeric(right))
        {
            throw Unsupported("%", left, right);
        }

        double dividend = ToDouble(left);
        double divisor = ToDouble(right);
        if (divisor == 0)
        {
            throw DivisionByZero();
        }

        double result = dividend % divisor;
        return new FloatValue(result != 0 && (result < 0) != (divisor < 0) ? result + divisor : result);
    }

    /// <inheritdoc />
    public ScriptValue Power(ScriptValue left, ScriptValue right)
    {
        if (left is IntegerValue baseValue && right is IntegerValue exponent && exponent.Value >= 0)
        {
            BigInteger result = BigInteger.Pow(baseValue.Value, (int)Math.Min(exponent.Value, 100_000));
            return result >= long.MinValue && result <= long.MaxValue && exponent.Value <= 100_000 ? new IntegerValue((long)result) : throw ScriptException.ArithmeticError("Integer overflow");
        }

        if (!IsNumeric(left) || !IsNumeric(right))
        {
            throw Unsupported("**", left, right);
        }

        return new FloatValue(Math.Pow(ToDouble(left), ToDouble(right)));
    }

    /// <inheritdoc />
    public ScriptValue Negate(ScriptValue value)
        => value switch
        {
            IntegerValue integer => integer.Value == long.MinValue ? throw ScriptException.ArithmeticError("Integer overflow") : new IntegerValue(-integer.Value),
            FloatValue number => new FloatValue(-number.Value),
            DurationValue duration => new DurationValue(-duration.Nanoseconds),
            PercentValue percent => new PercentValue(-percent.Value),
            _ => throw ScriptException.TypeError($"Cannot negate {value.TypeName}"),
        };

    /// <inheritdoc />
    public bool Equal(ScriptValue left, ScriptValue right)
        => left.ValueEquals(right);

    /// <inheritdoc />
    public int? Compare(ScriptValue left, ScriptValue right)
    {
        switch (left, right)
        {
            case (IntegerValue first, IntegerValue second):
                return first.Value.CompareTo(second.Value);
            case (IntegerValue or FloatValue, IntegerValue or FloatValue):
                double a = ToDouble(left);
                double b = ToDouble(right);
                return double.IsNaN(a) || double.IsNaN(b) ? null : a.CompareTo(b);
            case (StringValue first, StringValue second):
                return CompareScalars(first.Text, second.Text);
            case (DurationValue first, DurationValue second):
                return first.Nanoseconds.CompareTo(second.Nanoseconds);
            case (PercentValue first, PercentValue second):
                return double.IsNaN(first.Value) || double.IsNaN(second.Value) ? null : first.Value.CompareTo(second.Value);
            case (EnumerationMember first, EnumerationMember second) when ReferenceEquals(first.Type, second.Type):
                return first.Position.CompareTo(second.Position);
            case (ListValue first, ListValue second):
                ScriptException.EnsureStack();
                for (int index = 0; index < Math.Min(first.Count, second.Count); index++)
                {
                    int? item = Compare(first[index], second[index]);
                    if (item is null or not 0)
                    {
                        return item;
                    }
                }

                return first.Count.CompareTo(second.Count);
            default:
                throw ScriptException.TypeError($"Cannot compare {left.TypeName} and {right.TypeName}");
        }
    }

    /// <inheritdoc />
    public int CompareForSort(ScriptValue left, ScriptValue right)
        => Compare(left, right) ?? 0;

    /// <inheritdoc />
    public bool Less(ScriptValue left, ScriptValue right)
        => Compare(left, right) is < 0;

    /// <inheritdoc />
    public bool LessOrEqual(ScriptValue left, ScriptValue right)
        => Compare(left, right) is <= 0;

    /// <inheritdoc />
    public bool Greater(ScriptValue left, ScriptValue right)
        => Compare(left, right) is > 0;

    /// <inheritdoc />
    public bool GreaterOrEqual(ScriptValue left, ScriptValue right)
        => Compare(left, right) is >= 0;

    /// <inheritdoc />
    public bool Contains(ScriptValue item, ScriptValue container)
        => container switch
        {
            ListValue list => list.Items.Any(candidate => candidate.ValueEquals(item)),
            MapValue map => item is StringValue key ? map.Entries.ContainsKey(key.Text) : throw ScriptException.TypeError($"A map key is a String but the value is {item.TypeName}"),
            StringValue text => item is StringValue part ? text.Text.Contains(part.Text, StringComparison.Ordinal) : throw ScriptException.TypeError($"Only a String can be in a String but the value is {item.TypeName}"),
            SetValue set => set.Contains(item),
            RangeValue range => IsNumeric(item) ? range.Contains(ToDouble(item)) : throw ScriptException.TypeError($"Only a number can be in a Range but the value is {item.TypeName}"),
            BytesValue bytes => item is IntegerValue number ? number.Value is >= 0 and <= 255 && bytes.Data.Span.Contains((byte)number.Value) : throw ScriptException.TypeError($"Only an Integer can be in Bytes but the value is {item.TypeName}"),
            _ => throw ScriptException.TypeError($"Cannot test membership in {container.TypeName}"),
        };

    /// <inheritdoc />
    public bool IsType(ScriptValue value, ScriptType type)
        => type.Matches(value);

    /// <inheritdoc />
    public bool IsType(ScriptValue value, string typeName)
        => ScriptType.FromName(typeName) is ScriptType type ? type.Matches(value) : value.TypeName == typeName;

    /// <inheritdoc />
    public RangeValue MakeRange(ScriptValue start, ScriptValue end, bool isInclusive)
        => new(RangeEnd(start, "start"), RangeEnd(end, "end"), isInclusive);

    /// <inheritdoc />
    public ScriptValue Index(ScriptValue target, ScriptValue index)
    {
        switch (target)
        {
            case ListValue list when index is RangeValue range:
                (int listStart, int listCount) = ResolveSlice(range, list.Count);
                return ListValue.Of(list.Items.Skip(listStart).Take(listCount));
            case ListValue list:
                return list[Position(index, list.Count, "List")];
            case StringValue text when index is RangeValue range:
                (int textStart, int textCount) = ResolveSlice(range, text.Length);
                return new StringValue(text.Slice(textStart, textCount));
            case StringValue text:
                return new StringValue(text.Slice(Position(index, text.Length, "String"), 1));
            case BytesValue bytes when index is RangeValue range:
                (int byteStart, int byteCount) = ResolveSlice(range, bytes.Length);
                return new BytesValue(bytes.Data.Span.Slice(byteStart, byteCount));
            case BytesValue bytes:
                return new IntegerValue(bytes.Data.Span[Position(index, bytes.Length, "Bytes")]);
            case MapValue map when index is StringValue key:
                return map.Get(key.Text);
            case MapValue:
                throw ScriptException.TypeError($"A map is indexed by String but the index is {index.TypeName}");
            case RecordValue record when index is StringValue field:
                return record.Get(field.Text);
            case IIndexable indexable:
                return indexable.GetIndex(index);
            default:
                throw ScriptException.TypeError($"Cannot index {target.TypeName} with {index.TypeName}");
        }
    }

    /// <inheritdoc />
    public void SetIndex(ScriptValue target, ScriptValue index, ScriptValue value)
    {
        switch (target)
        {
            case ListValue list:
                list[Position(index, list.Count, "List")] = value;
                break;
            case MapValue map when index is StringValue key:
                map.Set(key.Text, value);
                break;
            case MapValue:
                throw ScriptException.TypeError($"A map is indexed by String but the index is {index.TypeName}");
            case RecordValue record when index is StringValue field:
                record.Set(field.Text, value);
                break;
            default:
                throw ScriptException.TypeError($"Cannot assign to an index of {target.TypeName}");
        }
    }

    /// <inheritdoc />
    public ScriptValue GetMember(ScriptValue target, string name)
    {
        string owner = Owner(target);
        switch (target)
        {
            case RecordValue record when record.Type.IndexOf(name) >= 0:
                return record.Get(name);
            case TypeValue type:
                return type.GetMember(name);
            case ErrorValue error:
                return name switch
                {
                    "Kind" => error.Kind,
                    "Message" => new StringValue(error.Message),
                    "Data" => error.Data,
                    "StackTrace" => error.StackTrace,
                    _ => throw NoMember(target, name, ["Kind", "Message", "Data", "StackTrace"]),
                };
            case EnumerationMember member when name is "Name" or "Value":
                return name == "Name" ? new StringValue(member.Name) : member.Value;
        }

        if (registry.FindInstanceProperty(owner, name) is BuiltinProperty property)
        {
            return property.Getter(target);
        }

        if (registry.FindMethod(owner, name) is BuiltinFunction method)
        {
            return new FunctionValue(method.ToCallable(target));
        }

        if (target is MapValue map)
        {
            return map.Get(name);
        }

        throw NoMember(target, name, registry.SuggestInstanceMembers(owner, name).Concat(target is RecordValue owned ? owned.Type.Fields.Select(item => item.Name) : []));
    }

    /// <inheritdoc />
    public void SetMember(ScriptValue target, string name, ScriptValue value)
    {
        switch (target)
        {
            case RecordValue record:
                record.Set(name, value);
                break;
            case MapValue map:
                map.Set(name, value);
                break;
            default:
                throw ScriptException.TypeError($"Cannot assign to member '{name}' of {target.TypeName}");
        }
    }

    /// <inheritdoc />
    public BuiltinFunction? FindMethod(ScriptValue receiver, string name)
        => registry.FindMethod(Owner(receiver), name);

    /// <inheritdoc />
    public ValueTask<ScriptValue> CallMethod(ScriptValue receiver, string name, CallArguments arguments, CancellationToken cancellation = default)
    {
        if (FindMethod(receiver, name) is BuiltinFunction method)
        {
            return method.Invoke(receiver, arguments, cancellation);
        }

        if (receiver is MapValue map && map.Get(name) is FunctionValue function)
        {
            return function.Callable.Invoke(arguments, cancellation);
        }

        if (receiver is RecordValue record && record.Type.IndexOf(name) >= 0 && record.Get(name) is FunctionValue stored)
        {
            return stored.Callable.Invoke(arguments, cancellation);
        }

        throw NoMember(receiver, name, registry.SuggestInstanceMembers(Owner(receiver), name));
    }

    /// <inheritdoc />
    public ValueTask<ScriptValue> Call(ScriptValue callee, CallArguments arguments, CancellationToken cancellation = default)
        => callee switch
        {
            FunctionValue function => function.Callable.Invoke(arguments, cancellation),
            RecordType record => ValueTask.FromResult<ScriptValue>(record.Create(arguments)),
            _ => throw ScriptException.TypeError($"{callee.TypeName} is not callable"),
        };

    /// <inheritdoc />
    public IEnumerable<ScriptValue> Iterate(ScriptValue value)
        => value switch
        {
            ListValue list => IterateList(list),
            RangeValue range => range.Values().Select(number => (ScriptValue)new IntegerValue(number)),
            StringValue text => text.Scalars().Select(scalar => (ScriptValue)new StringValue(scalar)),
            MapValue map => map.Entries.ToList().Select(entry => (ScriptValue)ListValue.Of([new StringValue(entry.Key), entry.Value])),
            SetValue set => set.Items.ToList(),
            BytesValue bytes => bytes.Data.ToArray().Select(item => (ScriptValue)new IntegerValue(item)),
            _ => throw ScriptException.TypeError($"Cannot iterate {value.TypeName}"),
        };

    /// <inheritdoc />
    public IEnumerable<KeyValuePair<string, ScriptValue>> SpreadMap(ScriptValue value)
        => value switch
        {
            MapValue map => map.Entries.ToList(),
            RecordValue record => record.ToMap().Entries.ToList(),
            _ => throw ScriptException.TypeError($"Cannot spread {value.TypeName} into a map"),
        };

    /// <inheritdoc />
    public (IReadOnlyList<ScriptValue> Items, ListValue Remaining) DestructureList(ScriptValue value, int count, bool hasRest)
    {
        if (value is not ListValue list)
        {
            throw ScriptException.TypeError($"Cannot destructure {value.TypeName} as a list");
        }

        List<ScriptValue> items = [];
        for (int index = 0; index < count; index++)
        {
            items.Add(index < list.Count ? list[index] : NullValue.Instance);
        }

        return (items, hasRest ? ListValue.Of(list.Items.Skip(count)) : new ListValue());
    }

    /// <inheritdoc />
    public (IReadOnlyList<ScriptValue> Values, MapValue Remaining) DestructureMap(ScriptValue value, IReadOnlyList<string> keys)
    {
        MapValue map = value switch
        {
            MapValue source => source,
            RecordValue record => record.ToMap(),
            _ => throw ScriptException.TypeError($"Cannot destructure {value.TypeName} as a map"),
        };

        MapValue rest = MapValue.Of(map.Entries.Where(entry => !keys.Contains(entry.Key)));
        return ([.. keys.Select(map.Get)], rest);
    }

    /// <inheritdoc />
    public ScriptValue ToInteger(ScriptValue value, ScriptValue? fallback = null)
    {
        switch (value)
        {
            case IntegerValue:
                return value;
            case FloatValue number when double.IsFinite(number.Value) && Math.Abs(Math.Truncate(number.Value)) < 9.2e18:
                return new IntegerValue((long)Math.Truncate(number.Value));
            case BooleanValue boolean:
                return new IntegerValue(boolean.Value ? 1 : 0);
            case StringValue text when long.TryParse(text.Text, NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long parsed):
                return new IntegerValue(parsed);
            default:
                return fallback ?? throw ScriptException.ValueError($"Cannot convert {value.Describe()} to Integer");
        }
    }

    /// <inheritdoc />
    public ScriptValue ToFloat(ScriptValue value, ScriptValue? fallback = null)
    {
        switch (value)
        {
            case FloatValue:
                return value;
            case IntegerValue integer:
                return new FloatValue(integer.Value);
            case BooleanValue boolean:
                return new FloatValue(boolean.Value ? 1 : 0);
            case PercentValue percent:
                return new FloatValue(percent.Ratio);
            case StringValue text when double.TryParse(text.Text, NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite | NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint | NumberStyles.AllowExponent, CultureInfo.InvariantCulture, out double parsed) && double.IsFinite(parsed):
                return new FloatValue(parsed);
            default:
                return fallback ?? throw ScriptException.ValueError($"Cannot convert {value.Describe()} to Float");
        }
    }

    /// <inheritdoc />
    public string? FindJsonProblem(ScriptValue value)
        => FindJsonProblem(value, new HashSet<ScriptValue>(ReferenceEqualityComparer.Instance));

    /// <inheritdoc />
    public ScriptValue CopyJsonCompatible(ScriptValue value)
    {
        string? problem = FindJsonProblem(value);
        if (problem is not null)
        {
            throw ScriptException.TypeError($"The value is not JSON compatible: {problem}");
        }

        return Copy(value);
    }

    private string Owner(ScriptValue value)
        => value switch
        {
            RecordValue => "Record",
            EnumerationMember => "EnumerationMember",
            _ => value.TypeName,
        };

    private string? FindJsonProblem(ScriptValue value, HashSet<ScriptValue> path)
    {
        switch (value)
        {
            case NullValue or BooleanValue or IntegerValue or FloatValue or StringValue or ColorValue or DurationValue or EnumerationMember:
                return null;
            case ListValue or MapValue or RecordValue:
                if (!path.Add(value))
                {
                    return "a cyclic value";
                }

                IEnumerable<ScriptValue> children = value switch
                {
                    ListValue list => list.Items,
                    MapValue map => map.Entries.Values,
                    _ => Enumerable.Range(0, ((RecordValue)value).Type.Fields.Count).Select(((RecordValue)value).GetAt),
                };

                foreach (ScriptValue child in children)
                {
                    string? problem = FindJsonProblem(child, path);
                    if (problem is not null)
                    {
                        return problem;
                    }
                }

                path.Remove(value);
                return null;
            default:
                return $"a {value.TypeName}";
        }
    }
}
