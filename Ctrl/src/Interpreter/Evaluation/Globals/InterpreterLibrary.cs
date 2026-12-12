namespace Markwardt.ControlScript;

/// <summary>
/// Registers the globals the interpreter itself provides: <c>Exit</c> and <c>LinearGradient</c>, and documentation entries for the per-program <c>Untrack</c> and <c>OnCleanup</c>.
/// </summary>
internal sealed class InterpreterLibrary : IBuiltinLibrary
{
    /// <inheritdoc />
    public void Register(IBuiltinRegistry registry)
    {
        registry.FunctionSlot(string.Empty, "Exit(code = ExitCode.Success)", "Stops the instance immediately with an exit code.", arguments => throw new ExitRequestedException(ToCode(arguments[0])));
        registry.FunctionSlot(string.Empty, "LinearGradient(angle, ...stops)", "A linear gradient. Stops are colors, or [position, color] with position from 0 to 1.", arguments => CreateGradient(arguments));
        registry.FunctionSlot(string.Empty, "Untrack(action)", "Runs the function without recording state dependencies and returns its value.", _ => throw ScriptException.UnsupportedError("Untrack is provided by the running program"));
        registry.FunctionSlot(string.Empty, "OnCleanup(action)", "Inside an effect, registers a function to run before the next run and on teardown.", _ => throw ScriptException.UnsupportedError("OnCleanup is provided by the running program"));
    }

    private int ToCode(ScriptValue value)
    {
        long code = value switch
        {
            IntegerValue integer => integer.Value,
            EnumerationMember { Value: IntegerValue member } when member.Value >= 0 => member.Value,
            _ => throw ScriptException.TypeError($"Exit needs an Integer or an ExitCode member but got {value.TypeName}"),
        };

        return code is >= 0 and <= 255 ? (int)code : throw ScriptException.ValueError($"An exit code is from 0 to 255 but got {code}");
    }

    private ScriptValue CreateGradient(BoundArguments arguments)
    {
        double angle = arguments.Number(0);
        ValueList given = arguments.As<ListValue>(1).Items;
        if (given.Count == 0)
        {
            throw ScriptException.ValueError("LinearGradient needs at least one color stop");
        }

        List<KeyValuePair<double, ColorValue>> stops = [];
        for (int index = 0; index < given.Count; index++)
        {
            switch (given[index])
            {
                case ColorValue color:
                    stops.Add(new(given.Count == 1 ? 0 : (double)index / (given.Count - 1), color));
                    break;
                case ListValue { Count: 2 } pair when pair[1] is ColorValue stopColor && pair[0] is IntegerValue or NumberValue:
                    stops.Add(new(pair[0] is IntegerValue whole ? whole.Value : ((NumberValue)pair[0]).Value, stopColor));
                    break;
                default:
                    throw ScriptException.TypeError($"A gradient stop is a Color or [position, color] but got {given[index].Describe()}");
            }
        }

        return new GradientValue(angle, stops);
    }
}
