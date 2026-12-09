namespace Markwardt.ControlScript;

/// <summary>
/// A typed D-Bus value. The signature fully determines the kind: a basic type holds its boxed value in <see cref="Scalar"/>, and a container (array, structure, dictionary entry, variant) holds its elements in <see cref="Items"/>.
/// </summary>
internal sealed record DbusValue
{
    /// <summary>
    /// Gets the complete type signature of the value, such as <c>s</c>, <c>a{sv}</c> or <c>(ii)</c>.
    /// </summary>
    public required string Signature { get; init; }

    /// <summary>
    /// Gets the boxed value of a basic type: <see cref="byte"/>, <see cref="bool"/>, <see cref="short"/>, <see cref="ushort"/>, <see cref="int"/>, <see cref="uint"/>, <see cref="long"/>, <see cref="ulong"/>, <see cref="double"/> or <see cref="string"/>.
    /// </summary>
    public object? Scalar { get; init; }

    /// <summary>
    /// Gets the elements of an array, the fields of a structure, the key and value of a dictionary entry, or the single inner value of a variant.
    /// </summary>
    public IReadOnlyList<DbusValue> Items { get; init; } = [];

    /// <summary>
    /// Gets whether the value is an array, structure, dictionary entry or variant.
    /// </summary>
    public bool IsContainer => Signature[0] is 'a' or '(' or '{' or 'v';
}

/// <summary>
/// Constructors of typed D-Bus values.
/// </summary>
internal static class DbusValues
{
    extension(DbusValue)
    {
        /// <summary>
        /// Creates a byte value.
        /// </summary>
        /// <param name="value">The value.</param>
        /// <returns>The typed value.</returns>
        public static DbusValue Byte(byte value)
            => new() { Signature = "y", Scalar = value };

        /// <summary>
        /// Creates a boolean value.
        /// </summary>
        /// <param name="value">The value.</param>
        /// <returns>The typed value.</returns>
        public static DbusValue Boolean(bool value)
            => new() { Signature = "b", Scalar = value };

        /// <summary>
        /// Creates a signed 16-bit value.
        /// </summary>
        /// <param name="value">The value.</param>
        /// <returns>The typed value.</returns>
        public static DbusValue Int16(short value)
            => new() { Signature = "n", Scalar = value };

        /// <summary>
        /// Creates an unsigned 16-bit value.
        /// </summary>
        /// <param name="value">The value.</param>
        /// <returns>The typed value.</returns>
        public static DbusValue UInt16(ushort value)
            => new() { Signature = "q", Scalar = value };

        /// <summary>
        /// Creates a signed 32-bit value.
        /// </summary>
        /// <param name="value">The value.</param>
        /// <returns>The typed value.</returns>
        public static DbusValue Int32(int value)
            => new() { Signature = "i", Scalar = value };

        /// <summary>
        /// Creates an unsigned 32-bit value.
        /// </summary>
        /// <param name="value">The value.</param>
        /// <returns>The typed value.</returns>
        public static DbusValue UInt32(uint value)
            => new() { Signature = "u", Scalar = value };

        /// <summary>
        /// Creates a signed 64-bit value.
        /// </summary>
        /// <param name="value">The value.</param>
        /// <returns>The typed value.</returns>
        public static DbusValue Int64(long value)
            => new() { Signature = "x", Scalar = value };

        /// <summary>
        /// Creates an unsigned 64-bit value.
        /// </summary>
        /// <param name="value">The value.</param>
        /// <returns>The typed value.</returns>
        public static DbusValue UInt64(ulong value)
            => new() { Signature = "t", Scalar = value };

        /// <summary>
        /// Creates a double value.
        /// </summary>
        /// <param name="value">The value.</param>
        /// <returns>The typed value.</returns>
        public static DbusValue Double(double value)
            => new() { Signature = "d", Scalar = value };

        /// <summary>
        /// Creates a string value.
        /// </summary>
        /// <param name="value">The value.</param>
        /// <returns>The typed value.</returns>
        public static DbusValue String(string value)
            => new() { Signature = "s", Scalar = value };

        /// <summary>
        /// Creates an object path value.
        /// </summary>
        /// <param name="value">The path.</param>
        /// <returns>The typed value.</returns>
        public static DbusValue ObjectPath(string value)
            => new() { Signature = "o", Scalar = value };

        /// <summary>
        /// Creates a signature value.
        /// </summary>
        /// <param name="value">The signature text.</param>
        /// <returns>The typed value.</returns>
        public static DbusValue TypeSignature(string value)
            => new() { Signature = "g", Scalar = value };

        /// <summary>
        /// Wraps a value in a variant.
        /// </summary>
        /// <param name="value">The inner value.</param>
        /// <returns>The variant.</returns>
        public static DbusValue Variant(DbusValue value)
            => new() { Signature = "v", Items = [value] };

        /// <summary>
        /// Creates an array.
        /// </summary>
        /// <param name="elementSignature">The signature of one element.</param>
        /// <param name="items">The elements.</param>
        /// <returns>The array.</returns>
        public static DbusValue Array(string elementSignature, IEnumerable<DbusValue> items)
            => new() { Signature = "a" + elementSignature, Items = [.. items] };

        /// <summary>
        /// Creates a structure.
        /// </summary>
        /// <param name="fields">The fields.</param>
        /// <returns>The structure.</returns>
        public static DbusValue Struct(IEnumerable<DbusValue> fields)
        {
            List<DbusValue> items = [.. fields];
            return new() { Signature = "(" + string.Concat(items.Select(item => item.Signature)) + ")", Items = items };
        }

        /// <summary>
        /// Creates a dictionary entry.
        /// </summary>
        /// <param name="key">The key.</param>
        /// <param name="value">The value.</param>
        /// <returns>The entry.</returns>
        public static DbusValue Entry(DbusValue key, DbusValue value)
            => new() { Signature = "{" + key.Signature + value.Signature + "}", Items = [key, value] };

        /// <summary>
        /// Creates a dictionary from string keys and variant values (<c>a{sv}</c>).
        /// </summary>
        /// <param name="entries">The entries.</param>
        /// <returns>The dictionary.</returns>
        public static DbusValue Dictionary(IEnumerable<KeyValuePair<string, DbusValue>> entries)
            => DbusValue.Array("{sv}", entries.Select(entry => DbusValue.Entry(DbusValue.String(entry.Key), DbusValue.Variant(entry.Value))));
    }
}
