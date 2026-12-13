namespace Markwardt.ControlScript;

/// <summary>
/// A register of the bytecode machine. An <c>Integer</c>, a <c>Number</c> and a <c>Condition</c> are held as bits inside the slot, with no allocation; every other value is held by reference.
/// A value is boxed into a <see cref="ScriptValue"/> only where it leaves the registers, such as into a container, a variable or a built-in function.
/// </summary>
internal readonly struct Slot
{
    private static readonly object integerTag = new();
    private static readonly object numberTag = new();
    private static readonly object conditionTag = new();

    /// <summary>
    /// Gets the slot of a register that holds nothing, such as a parameter no argument was passed for.
    /// </summary>
    public static Slot Empty => default;

    /// <summary>
    /// Gets the slot that holds <c>null</c>.
    /// </summary>
    public static Slot Null { get; } = new(NullValue.Instance, 0);

    /// <summary>
    /// Creates the slot of an integer.
    /// </summary>
    /// <param name="value">The integer.</param>
    /// <returns>The slot.</returns>
    public static Slot FromInteger(long value)
        => new(integerTag, value);

    /// <summary>
    /// Gives a register that already holds an integer another one. Only the bits are written, so the runtime has no reference to track.
    /// </summary>
    /// <param name="target">The register, which holds an integer.</param>
    /// <param name="value">The integer.</param>
    public static void Recount(ref Slot target, long value)
        => Unsafe.AsRef(in target.bits) = value;

    /// <summary>
    /// Puts an integer in a register, writing only the bits when it holds an integer already.
    /// </summary>
    /// <param name="target">The register.</param>
    /// <param name="value">The integer.</param>
    public static void StoreInteger(ref Slot target, long value)
    {
        if (ReferenceEquals(target.reference, integerTag))
        {
            Unsafe.AsRef(in target.bits) = value;
        }
        else
        {
            target = new(integerTag, value);
        }
    }

    /// <summary>
    /// Creates the slot of a number.
    /// </summary>
    /// <param name="value">The number.</param>
    /// <returns>The slot.</returns>
    public static Slot FromNumber(double value)
        => new(numberTag, BitConverter.DoubleToInt64Bits(value));

    /// <summary>
    /// Creates the slot of a condition.
    /// </summary>
    /// <param name="value">The condition.</param>
    /// <returns>The slot.</returns>
    public static Slot FromCondition(bool value)
        => new(conditionTag, value ? 1 : 0);

    /// <summary>
    /// Creates the slot of a value that is held by reference, which is any value other than an integer, a number or a condition.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The slot.</returns>
    public static Slot FromReference(ScriptValue value)
        => new(value, 0);

    /// <summary>
    /// Creates the slot of a value, unboxing an integer, a number or a condition.
    /// </summary>
    /// <param name="value">The value, or <see langword="null" /> for an empty slot.</param>
    /// <returns>The slot.</returns>
    public static Slot From(ScriptValue? value)
        => value switch
        {
            null => default,
            IntegerValue integer => FromInteger(integer.Value),
            NumberValue number => FromNumber(number.Value),
            ConditionValue condition => FromCondition(condition.Value),
            _ => new(value, 0),
        };

    /// <summary>
    /// Converts an integer to its slot.
    /// </summary>
    /// <param name="value">The integer.</param>
    public static implicit operator Slot(long value)
        => FromInteger(value);

    /// <summary>
    /// Converts a number to its slot.
    /// </summary>
    /// <param name="value">The number.</param>
    public static implicit operator Slot(double value)
        => FromNumber(value);

    /// <summary>
    /// Converts a condition to its slot.
    /// </summary>
    /// <param name="value">The condition.</param>
    public static implicit operator Slot(bool value)
        => FromCondition(value);

    /// <summary>
    /// Converts text to its slot, or a <see langword="null" /> string to the slot of <c>null</c>.
    /// </summary>
    /// <param name="value">The string.</param>
    public static implicit operator Slot(string? value)
        => value is null ? Null : new(new TextValue(value), 0);

    /// <summary>
    /// Converts a value to its slot, unboxing an integer, a number or a condition.
    /// </summary>
    /// <param name="value">The value.</param>
    public static implicit operator Slot(ScriptValue value)
        => From(value);

    private Slot(object? reference, long bits)
    {
        this.reference = reference;
        this.bits = bits;
    }

    private readonly object? reference;
    private readonly long bits;

    /// <summary>
    /// Gets whether the slot holds nothing.
    /// </summary>
    public bool IsEmpty => reference is null;

    /// <summary>
    /// Gets whether the slot holds <c>null</c>.
    /// </summary>
    public bool IsNull => reference is NullValue;

    /// <summary>
    /// Gets whether the slot holds an integer.
    /// </summary>
    public bool IsInteger => ReferenceEquals(reference, integerTag);

    /// <summary>
    /// Gets whether the slot holds a number.
    /// </summary>
    public bool IsNumber => ReferenceEquals(reference, numberTag);

    /// <summary>
    /// Gets whether the slot holds a condition.
    /// </summary>
    public bool IsCondition => ReferenceEquals(reference, conditionTag);

    /// <summary>
    /// Gets whether the slot holds an integer, a number or a condition, which are held without a reference.
    /// </summary>
    public bool IsPrimitive => ReferenceEquals(reference, integerTag) || ReferenceEquals(reference, numberTag) || ReferenceEquals(reference, conditionTag);

    /// <summary>
    /// Gets the integer. Only meaningful when <see cref="IsInteger"/>.
    /// </summary>
    public long Integer => bits;

    /// <summary>
    /// Gets the number. Only meaningful when <see cref="IsNumber"/>.
    /// </summary>
    public double Number => BitConverter.Int64BitsToDouble(bits);

    /// <summary>
    /// Gets the condition. Only meaningful when <see cref="IsCondition"/>.
    /// </summary>
    public bool Condition => bits != 0;

    /// <summary>
    /// Gets the held value as an object, boxing an integer, a number or a condition, or <see langword="null" /> for an empty slot.
    /// </summary>
    public ScriptValue? Value
    {
        get
        {
            if (reference is ScriptValue value)
            {
                return value;
            }

            if (reference is null)
            {
                return null;
            }

            return ReferenceEquals(reference, integerTag) ? IntegerValue.Of(bits) : ReferenceEquals(reference, numberTag) ? new NumberValue(Number) : ConditionValue.Of(bits != 0);
        }
    }

    /// <summary>
    /// Compares with another slot using the language's <c>==</c>, without boxing when both hold an integer, a number or a condition.
    /// </summary>
    /// <param name="other">The other slot, which holds a value.</param>
    /// <returns>Whether the values are equal.</returns>
    public bool ValueEquals(Slot other)
    {
        if (IsInteger && other.IsInteger)
        {
            return bits == other.bits;
        }

        if (IsNumber && other.IsNumber)
        {
            return Number == other.Number;
        }

        if (IsCondition && other.IsCondition)
        {
            return bits == other.bits;
        }

        return Value!.ValueEquals(other.Value!);
    }

    /// <summary>
    /// Gets the value held by reference, or <see langword="null" /> when the slot is empty or holds an integer, a number or a condition.
    /// </summary>
    public ScriptValue? Reference => reference as ScriptValue;
}
