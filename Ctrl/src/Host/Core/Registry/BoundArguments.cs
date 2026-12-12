namespace Markwardt.ControlScript;

/// <summary>
/// The arguments of one call to a built-in, matched to its parameters, with typed accessors that throw <c>TypeError</c> naming the parameter.
/// </summary>
/// <param name="function">The called function.</param>
/// <param name="receiver">The receiver of a method call, or <see langword="null" />.</param>
/// <param name="values">One value per parameter, defaults applied.</param>
/// <param name="provided">A bit for each parameter that was given by the caller.</param>
/// <param name="extraNamed">The named arguments no parameter took, for functions that accept any.</param>
internal sealed class BoundArguments(BuiltinFunction function, ScriptValue? receiver, Slot[] values, ulong provided, IReadOnlyList<KeyValuePair<string, ScriptValue>> extraNamed)
{
    private Slot[] values = values;
    private ulong provided = provided;

    /// <summary>
    /// Gets the called function.
    /// </summary>
    public BuiltinFunction Function { get; private set; } = function;

    /// <summary>
    /// Gets the receiver of a method call.
    /// </summary>
    public ScriptValue Receiver { get; private set; } = receiver ?? NullValue.Instance;

    /// <summary>
    /// Gets the named arguments no parameter took.
    /// </summary>
    public IReadOnlyList<KeyValuePair<string, ScriptValue>> ExtraNamed { get; private set; } = extraNamed;

    /// <summary>
    /// Gets the value of a parameter.
    /// </summary>
    /// <param name="index">The parameter index.</param>
    public ScriptValue this[int index] => values[index].Value!;

    /// <summary>
    /// Gets a value buffer for another call of a function that keeps no reference to its arguments, reusing this one when it is large enough.
    /// </summary>
    /// <param name="count">How many parameters the function has.</param>
    /// <returns>The buffer, whose first <paramref name="count"/> entries the binding fills.</returns>
    public Slot[] Buffer(int count)
        => values.Length >= count ? values : values = new Slot[Math.Max(count, 4)];

    /// <summary>
    /// Makes this the arguments of another call, after its values were written into <see cref="Buffer"/>.
    /// </summary>
    /// <param name="called">The called function.</param>
    /// <param name="on">The receiver of a method call, or <see langword="null" />.</param>
    /// <param name="given">A bit for each parameter that was given by the caller.</param>
    public void Reuse(BuiltinFunction called, ScriptValue? on, ulong given)
    {
        Function = called;
        Receiver = on ?? NullValue.Instance;
        provided = given;
        ExtraNamed = [];
    }

    /// <summary>
    /// Lets go of the values of a call that has ended, so that reusing the arguments keeps nothing alive.
    /// </summary>
    public void Release()
    {
        Array.Clear(values);
        Receiver = NullValue.Instance;
    }

    /// <summary>
    /// Gets the value of a parameter without boxing an integer, a number or a condition.
    /// </summary>
    /// <param name="index">The parameter index.</param>
    /// <returns>The value.</returns>
    public Slot GetSlot(int index)
        => values[index];

    private string Describe<TValue>()
        where TValue : ScriptValue
    {
        string name = typeof(TValue).Name;
        return name.EndsWith("Value", StringComparison.Ordinal) ? name[..^5] : name;
    }

    /// <summary>
    /// Tells whether the caller gave a parameter.
    /// </summary>
    /// <param name="index">The parameter index.</param>
    /// <returns>Whether it was given.</returns>
    public bool IsProvided(int index)
        => (provided & (1UL << index)) != 0;

    /// <summary>
    /// Tells whether a parameter is null.
    /// </summary>
    /// <param name="index">The parameter index.</param>
    /// <returns>Whether the value is null.</returns>
    public bool IsNull(int index)
        => values[index].IsNull;

    /// <summary>
    /// Gets the receiver as a given type.
    /// </summary>
    /// <typeparam name="TValue">The expected type.</typeparam>
    /// <returns>The receiver.</returns>
    public TValue Self<TValue>()
        where TValue : ScriptValue
        => Receiver as TValue ?? throw ScriptException.TypeError($"{Function.QualifiedName} needs a {Describe<TValue>()} receiver but got {Receiver.TypeName}");

    /// <summary>
    /// Gets a parameter as a given type.
    /// </summary>
    /// <typeparam name="TValue">The expected type.</typeparam>
    /// <param name="index">The parameter index.</param>
    /// <returns>The value.</returns>
    public TValue As<TValue>(int index)
        where TValue : ScriptValue
        => values[index].Value as TValue ?? throw Mismatch(index, Describe<TValue>());

    /// <summary>
    /// Gets a parameter as text.
    /// </summary>
    /// <param name="index">The parameter index.</param>
    /// <returns>The text.</returns>
    public string Text(int index)
        => As<TextValue>(index).Text;

    /// <summary>
    /// Gets a parameter as text, or <see langword="null" /> when it is null.
    /// </summary>
    /// <param name="index">The parameter index.</param>
    /// <returns>The text or null.</returns>
    public string? OptionalText(int index)
        => IsNull(index) ? null : Text(index);

    /// <summary>
    /// Gets a parameter as an integer.
    /// </summary>
    /// <param name="index">The parameter index.</param>
    /// <returns>The integer.</returns>
    public long Integer(int index)
        => values[index].IsInteger ? values[index].Integer : throw Mismatch(index, "Integer");

    /// <summary>
    /// Gets a parameter as an integer, or <see langword="null" /> when it is null.
    /// </summary>
    /// <param name="index">The parameter index.</param>
    /// <returns>The integer or null.</returns>
    public long? OptionalInteger(int index)
        => IsNull(index) ? null : Integer(index);

    /// <summary>
    /// Gets a parameter as a number (an integer converts).
    /// </summary>
    /// <param name="index">The parameter index.</param>
    /// <returns>The number.</returns>
    public double Number(int index)
        => values[index].IsNumber ? values[index].Number : values[index].IsInteger ? values[index].Integer : throw Mismatch(index, "Number");

    /// <summary>
    /// Gets a parameter as a boolean.
    /// </summary>
    /// <param name="index">The parameter index.</param>
    /// <returns>The boolean.</returns>
    public bool Condition(int index)
        => values[index].IsCondition ? values[index].Condition : throw Mismatch(index, "Condition");

    /// <summary>
    /// Gets a parameter as a callable.
    /// </summary>
    /// <param name="index">The parameter index.</param>
    /// <returns>The callable.</returns>
    public IScriptCallable Callable(int index)
        => As<FunctionValue>(index).Callable;

    /// <summary>
    /// Gets a parameter as a callable, or <see langword="null" /> when it is null.
    /// </summary>
    /// <param name="index">The parameter index.</param>
    /// <returns>The callable or null.</returns>
    public IScriptCallable? OptionalCallable(int index)
        => IsNull(index) ? null : Callable(index);

    /// <summary>
    /// Gets a parameter as an enumeration member of a built-in enumeration.
    /// </summary>
    /// <param name="index">The parameter index.</param>
    /// <param name="type">The enumeration.</param>
    /// <returns>The member.</returns>
    public EnumerationMember Member(int index, EnumerationType type)
        => values[index].Reference is EnumerationMember member && ReferenceEquals(member.Type, type) ? member : throw Mismatch(index, type.Name);

    /// <summary>
    /// Creates the <c>TypeError</c> for a wrongly typed parameter.
    /// </summary>
    /// <param name="index">The parameter index.</param>
    /// <param name="expected">The expected type name.</param>
    /// <returns>The exception.</returns>
    public ScriptException Mismatch(int index, string expected)
        => ScriptException.TypeError($"{Function.QualifiedName}: '{Function.Parameters[index].Name}' must be {expected} but is {values[index].Value!.TypeName}");
}
