namespace Markwardt.ControlScript;

/// <summary>
/// Converts between script values and typed D-Bus values.
/// </summary>
internal interface IDbusConverter
{
    /// <summary>
    /// Converts a script value to the type a signature declares.
    /// </summary>
    /// <param name="value">The script value.</param>
    /// <param name="signature">One complete type.</param>
    /// <returns>The typed value.</returns>
    /// <exception cref="ScriptException">A <c>ValueError</c> when the value does not fit the declared type.</exception>
    DbusValue ToDbus(ScriptValue value, string signature);

    /// <summary>
    /// Converts call arguments to the types a signature declares, one value per complete type.
    /// </summary>
    /// <param name="arguments">The script arguments.</param>
    /// <param name="signature">The input signature.</param>
    /// <returns>The typed arguments.</returns>
    /// <exception cref="ScriptException">A <c>ValueError</c> when the count or a type does not fit.</exception>
    IReadOnlyList<DbusValue> ToDbus(IReadOnlyList<ScriptValue> arguments, string signature);

    /// <summary>
    /// Converts a script value that has no declared type to a variant, inferring the type from the value.
    /// </summary>
    /// <param name="value">The script value.</param>
    /// <returns>The inferred typed value (not yet wrapped in a variant).</returns>
    /// <exception cref="ScriptException">A <c>ValueError</c> for a value with no D-Bus equivalent.</exception>
    DbusValue Infer(ScriptValue value);

    /// <summary>
    /// Converts a typed value to a script value: strings, integers, floats, booleans, lists and maps, with variants unwrapped.
    /// </summary>
    /// <param name="value">The typed value.</param>
    /// <returns>The script value.</returns>
    ScriptValue ToScript(DbusValue value);

    /// <summary>
    /// Converts the values of a reply: nothing is <c>null</c>, one value is itself and several are a list.
    /// </summary>
    /// <param name="values">The reply body.</param>
    /// <returns>The script value.</returns>
    ScriptValue ToScript(IReadOnlyList<DbusValue> values);
}

/// <inheritdoc />
internal sealed class DbusConverter : IDbusConverter
{
    private ScriptException Mismatch(ScriptValue value, string signature)
        => ScriptException.ValueError($"A {value.TypeName} does not fit the D-Bus type '{signature}'");

    private DbusValue Integer(ScriptValue value, string signature)
    {
        if (value is not IntegerValue { Value: long number })
        {
            throw Mismatch(value, signature);
        }

        try
        {
            return signature[0] switch
            {
                'y' => DbusValue.Byte(checked((byte)number)),
                'n' => DbusValue.Int16(checked((short)number)),
                'q' => DbusValue.UInt16(checked((ushort)number)),
                'i' => DbusValue.Int32(checked((int)number)),
                'u' => DbusValue.UInt32(checked((uint)number)),
                'x' => DbusValue.Int64(number),
                _ => DbusValue.UInt64(checked((ulong)number)),
            };
        }
        catch (OverflowException)
        {
            throw ScriptException.ValueError($"{number} is outside the range of the D-Bus type '{signature}'");
        }
    }

    private DbusValue Text(ScriptValue value, string signature)
    {
        if (value is not TextValue { Text: string text })
        {
            throw Mismatch(value, signature);
        }

        if (signature == "o" && !text.IsObjectPath())
        {
            throw ScriptException.ValueError($"'{text}' is not a valid D-Bus object path");
        }

        return signature == "s" ? DbusValue.String(text) : signature == "o" ? DbusValue.ObjectPath(text) : DbusValue.TypeSignature(text);
    }

    private DbusValue Key(string key, string signature)
    {
        if (signature is "s" or "o" or "g")
        {
            return Text(new TextValue(key), signature);
        }

        return long.TryParse(key, NumberStyles.Integer, CultureInfo.InvariantCulture, out long number) ? Integer(new IntegerValue(number), signature) : throw ScriptException.ValueError($"The map key '{key}' does not fit the D-Bus type '{signature}'");
    }

    private DbusValue Array(ScriptValue value, string signature)
    {
        string element = signature[1..];
        if (element[0] == '{')
        {
            IReadOnlyList<string> parts = element.MemberTypes();
            if (value is not MapValue map)
            {
                throw Mismatch(value, signature);
            }

            return DbusValue.Array(element, map.Entries.Select(entry => DbusValue.Entry(Key(entry.Key, parts[0]), ToDbus(entry.Value, parts[1]))));
        }

        if (element == "y" && value is BytesValue bytes)
        {
            return DbusValue.Array("y", bytes.Data.ToArray().Select(DbusValue.Byte));
        }

        return value is ListValue list ? DbusValue.Array(element, list.Items.Select(item => ToDbus(item, element))) : throw Mismatch(value, signature);
    }

    private DbusValue Structure(ScriptValue value, string signature)
    {
        IReadOnlyList<string> parts = signature.MemberTypes();
        if (value is not ListValue list || list.Count != parts.Count)
        {
            throw value is ListValue wrong ? ScriptException.ValueError($"The structure '{signature}' needs {parts.Count} values but got {wrong.Count}") : Mismatch(value, signature);
        }

        return DbusValue.Struct(parts.Select((part, index) => ToDbus(list[index], part)));
    }

    private ScriptValue Dictionary(DbusValue array)
    {
        MapValue map = new();
        foreach (DbusValue entry in array.Items)
        {
            DbusValue key = entry.Items[0];
            map.Set(key.Scalar is string text ? text : Convert.ToString(key.Scalar, CultureInfo.InvariantCulture) ?? string.Empty, ToScript(entry.Items[1]));
        }

        return map;
    }

    /// <inheritdoc />
    public DbusValue ToDbus(ScriptValue value, string signature)
    {
        switch (signature[0])
        {
            case 'y' or 'n' or 'q' or 'i' or 'u' or 'x' or 't':
                return Integer(value, signature);
            case 'b':
                return value is ConditionValue flag ? DbusValue.Boolean(flag.Value) : throw Mismatch(value, signature);
            case 'd':
                return value switch
                {
                    NumberValue real => DbusValue.Double(real.Value),
                    IntegerValue number => DbusValue.Double(number.Value),
                    _ => throw Mismatch(value, signature),
                };
            case 's' or 'o' or 'g':
                return Text(value, signature);
            case 'v':
                return DbusValue.Variant(Infer(value));
            case 'a':
                return Array(value, signature);
            case '(':
                return Structure(value, signature);
            default:
                throw ScriptException.UnsupportedError($"The D-Bus type '{signature}' cannot be passed from a script");
        }
    }

    /// <inheritdoc />
    public IReadOnlyList<DbusValue> ToDbus(IReadOnlyList<ScriptValue> arguments, string signature)
    {
        IReadOnlyList<string> types;
        try
        {
            types = signature.SplitTypes();
        }
        catch (FormatException exception)
        {
            throw ScriptException.ValueError(exception.Message);
        }

        return types.Count == arguments.Count ? [.. types.Select((type, index) => ToDbus(arguments[index], type))] : throw ScriptException.ValueError($"The signature '{signature}' needs {types.Count} arguments but got {arguments.Count}");
    }

    /// <inheritdoc />
    public DbusValue Infer(ScriptValue value)
    {
        switch (value)
        {
            case TextValue text:
                return DbusValue.String(text.Text);
            case ConditionValue flag:
                return DbusValue.Boolean(flag.Value);
            case IntegerValue { Value: long number }:
                return number is >= int.MinValue and <= int.MaxValue ? DbusValue.Int32((int)number) : DbusValue.Int64(number);
            case NumberValue real:
                return DbusValue.Double(real.Value);
            case BytesValue bytes:
                return DbusValue.Array("y", bytes.Data.ToArray().Select(DbusValue.Byte));
            case MapValue map:
                return DbusValue.Array("{sv}", map.Entries.Select(entry => DbusValue.Entry(DbusValue.String(entry.Key), DbusValue.Variant(Infer(entry.Value)))));
            case ListValue list:
                List<DbusValue> items = [.. list.Items.Select(Infer)];
                string? common = items.Count == 0 ? "s" : items.Select(item => item.Signature).Distinct().Count() == 1 ? items[0].Signature : null;
                return common is null ? DbusValue.Array("v", items.Select(DbusValue.Variant)) : DbusValue.Array(common, items);
            default:
                throw ScriptException.ValueError($"A {value.TypeName} has no D-Bus equivalent");
        }
    }

    /// <inheritdoc />
    public ScriptValue ToScript(DbusValue value)
    {
        switch (value.Signature[0])
        {
            case 'b':
                return ConditionValue.Of((bool)value.Scalar!);
            case 'y' or 'n' or 'q' or 'i' or 'u' or 'x':
                return new IntegerValue(Convert.ToInt64(value.Scalar, CultureInfo.InvariantCulture));
            case 't':
                ulong big = (ulong)value.Scalar!;
                return big <= long.MaxValue ? new IntegerValue((long)big) : new NumberValue(big);
            case 'd':
                return new NumberValue((double)value.Scalar!);
            case 's' or 'o' or 'g':
                return new TextValue((string)value.Scalar!);
            case 'v':
                return ToScript(value.Items[0]);
            case 'a' when value.Signature.Length > 1 && value.Signature[1] == '{':
                return Dictionary(value);
            default:
                return ListValue.Of(value.Items.Select(ToScript));
        }
    }

    /// <inheritdoc />
    public ScriptValue ToScript(IReadOnlyList<DbusValue> values)
        => values.Count switch
        {
            0 => NullValue.Instance,
            1 => ToScript(values[0]),
            _ => ListValue.Of(values.Select(ToScript)),
        };
}
