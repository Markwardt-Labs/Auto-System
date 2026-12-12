namespace Markwardt.ControlScript;

/// <summary>
/// The arguments of a call: positional values followed by named ones (a spread list is positional, a spread map is named).
/// </summary>
internal sealed record CallArguments
{
    /// <summary>
    /// Arguments that are empty.
    /// </summary>
    public static readonly CallArguments Empty = new();

    /// <summary>
    /// Creates arguments from positional values.
    /// </summary>
    /// <param name="positional">The values.</param>
    /// <returns>The arguments.</returns>
    public static CallArguments Of(params ScriptValue[] positional)
        => new() { Positional = positional };

    /// <summary>
    /// Creates arguments for a callback call, where a callee may declare fewer parameters than are passed.
    /// </summary>
    /// <param name="positional">The values.</param>
    /// <returns>The arguments.</returns>
    public static CallArguments Callback(params ScriptValue[] positional)
        => new() { Positional = positional, TrimExcess = true };

    private IReadOnlyList<ScriptValue>? boxed;
    private Slot[]? slots;

    /// <summary>
    /// Gets the positional values as objects, boxing them on first use when they were given as slots.
    /// </summary>
    public IReadOnlyList<ScriptValue> Positional
    {
        get => boxed ??= slots is null ? [] : Array.ConvertAll(slots, slot => slot.Value!);
        init => boxed = value;
    }

    /// <summary>
    /// Gets the positional values as slots, so that an integer, a number or a condition is read without boxing; values given as objects are unboxed on first use.
    /// </summary>
    public Slot[] PositionalSlots
    {
        get => slots ??= boxed is null ? [] : [.. boxed.Select(Slot.From)];
        init => slots = value;
    }

    /// <summary>
    /// Gets how many positional values there are.
    /// </summary>
    public int PositionalCount => slots?.Length ?? boxed?.Count ?? 0;

    private IReadOnlyList<KeyValuePair<string, ScriptValue>>? boxedNamed;
    private KeyValuePair<string, Slot>[]? namedSlots;

    /// <summary>
    /// Gets the named values in call order as objects, boxing them on first use when they were given as slots.
    /// </summary>
    public IReadOnlyList<KeyValuePair<string, ScriptValue>> Named
    {
        get => boxedNamed ??= namedSlots is null ? [] : [.. namedSlots.Select(pair => new KeyValuePair<string, ScriptValue>(pair.Key, pair.Value.Value!))];
        init => boxedNamed = value;
    }

    /// <summary>
    /// Gets the named values in call order as slots; values given as objects are unboxed on first use.
    /// </summary>
    public KeyValuePair<string, Slot>[] NamedSlots
    {
        get => namedSlots ??= boxedNamed is null ? [] : [.. boxedNamed.Select(pair => new KeyValuePair<string, Slot>(pair.Key, Slot.From(pair.Value)))];
        init => namedSlots = value;
    }

    /// <summary>
    /// Gets how many named values there are.
    /// </summary>
    public int NamedCount => namedSlots?.Length ?? boxedNamed?.Count ?? 0;

    /// <summary>
    /// Gets whether positional arguments beyond the callee's parameters are silently dropped (callbacks) rather than an error.
    /// </summary>
    public bool TrimExcess { get; init; }
}
