namespace Markwardt.ControlScript;

/// <summary>
/// The <c>Math</c> namespace.
/// </summary>
/// <param name="operations">The value operations.</param>
internal sealed class MathLibrary(IValueOperations operations) : IBuiltinLibrary
{
    private readonly Lock gate = new();
    private Random random = new();

    private long Locked(Func<long> body)
    {
        lock (gate)
        {
            return body();
        }
    }

    private double Locked(Func<double> body)
    {
        lock (gate)
        {
            return body();
        }
    }

    private Slot Whole(BoundArguments arguments, Func<double, double> round)
    {
        if (arguments.GetSlot(0).IsInteger)
        {
            return arguments.GetSlot(0);
        }

        double result = round(arguments.Number(0));
        return double.IsFinite(result) && Math.Abs(result) < 9.2e18 ? Slot.FromInteger((long)result) : Slot.FromNumber(result);
    }

    private bool Compares(BoundArguments arguments, int left, int right, out int order)
    {
        Slot first = arguments.GetSlot(left);
        Slot second = arguments.GetSlot(right);
        order = 0;
        if (first.IsInteger && second.IsInteger)
        {
            order = first.Integer.CompareTo(second.Integer);
            return true;
        }

        if (first.IsNumber && second.IsNumber)
        {
            order = first.Number.CompareTo(second.Number);
            return !double.IsNaN(first.Number) && !double.IsNaN(second.Number);
        }

        return false;
    }

    private int Compare(BoundArguments arguments, int left, int right)
        => Compares(arguments, left, right, out int order) ? order : operations.CompareForSort(arguments[left], arguments[right]);

    /// <inheritdoc />
    public void Register(IBuiltinRegistry registry)
    {
        string owner = "Math";
        registry.Constant(owner, "Pi", "The ratio of a circle's circumference to its diameter.", Math.PI);
        registry.Constant(owner, "Tau", "Two pi.", Math.Tau);
        registry.Constant(owner, "Euler", "The base of natural logarithms.", Math.E);
        registry.Constant(owner, "Infinity", "Positive infinity.", double.PositiveInfinity);
        registry.Constant(owner, "NotANumber", "The not-a-number value.", double.NaN);
        registry.FunctionSlot(owner, "Absolute(value)", "The absolute value.", arguments => arguments.GetSlot(0).IsInteger
            ? (arguments.Integer(0) == long.MinValue ? throw ScriptException.ArithmeticError("Integer overflow") : Slot.FromInteger(Math.Abs(arguments.Integer(0))))
            : Slot.FromNumber(Math.Abs(arguments.Number(0))));
        registry.FunctionSlot(owner, "Sign(value)", "-1, 0 or 1.", arguments => double.IsNaN(arguments.Number(0)) ? double.NaN : Math.Sign(arguments.Number(0)));
        registry.FunctionSlot(owner, "FloorDivide(dividend, divisor)", "Floor division of integers.", arguments =>
        {
            long dividend = arguments.Integer(0);
            long divisor = arguments.Integer(1);
            if (divisor == 0)
            {
                throw ScriptException.ArithmeticError("Division by zero");
            }

            if (dividend == long.MinValue && divisor == -1)
            {
                throw ScriptException.ArithmeticError("Integer overflow");
            }

            long quotient = dividend / divisor;
            return dividend % divisor != 0 && (dividend < 0) != (divisor < 0) ? quotient - 1 : quotient;
        });
        registry.FunctionSlot(owner, "Minimum(first, second)", "The smaller value.", arguments => Compare(arguments, 0, 1) <= 0 ? arguments.GetSlot(0) : arguments.GetSlot(1));
        registry.FunctionSlot(owner, "Maximum(first, second)", "The larger value.", arguments => Compare(arguments, 0, 1) >= 0 ? arguments.GetSlot(0) : arguments.GetSlot(1));
        registry.FunctionSlot(owner, "Clamp(value, lowest, highest)", "Limits a value to a range.", arguments =>
        {
            if (Compare(arguments, 1, 2) > 0)
            {
                throw ScriptException.ValueError("The lowest value cannot exceed the highest");
            }

            return Compare(arguments, 0, 1) < 0 ? arguments.GetSlot(1) : Compare(arguments, 0, 2) > 0 ? arguments.GetSlot(2) : arguments.GetSlot(0);
        });
        registry.FunctionSlot(owner, "Floor(value)", "Rounds down.", arguments => Whole(arguments, Math.Floor));
        registry.FunctionSlot(owner, "Ceiling(value)", "Rounds up.", arguments => Whole(arguments, Math.Ceiling));
        registry.FunctionSlot(owner, "Truncate(value)", "Rounds toward zero.", arguments => Whole(arguments, Math.Truncate));
        registry.FunctionSlot(owner, "Round(value, digits = 0)", "Rounds half away from zero; an Integer when digits is 0, otherwise a Number.", arguments =>
        {
            long digits = arguments.Integer(1);
            if (digits is < 0 or > 15)
            {
                throw ScriptException.ValueError("The digits must be from 0 to 15");
            }

            return digits == 0 ? Whole(arguments, value => Math.Round(value, MidpointRounding.AwayFromZero)) : Math.Round(arguments.Number(0), (int)digits, MidpointRounding.AwayFromZero);
        });
        registry.FunctionSlot(owner, "SquareRoot(value)", "The square root.", arguments => Math.Sqrt(arguments.Number(0)));
        registry.FunctionSlot(owner, "Power(base, exponent)", "Raises to a power, like the ** operator.", arguments => operations.Power(arguments[0], arguments[1]));
        registry.FunctionSlot(owner, "Exponential(value)", "e raised to the value.", arguments => Math.Exp(arguments.Number(0)));
        registry.FunctionSlot(owner, "Logarithm(value, base = null)", "The natural logarithm, or the logarithm in a base.", arguments => arguments.IsNull(1) ? Math.Log(arguments.Number(0)) : Math.Log(arguments.Number(0), arguments.Number(1)));
        registry.FunctionSlot(owner, "Sine(value)", "Sine of an angle in radians.", arguments => Math.Sin(arguments.Number(0)));
        registry.FunctionSlot(owner, "Cosine(value)", "Cosine of an angle in radians.", arguments => Math.Cos(arguments.Number(0)));
        registry.FunctionSlot(owner, "Tangent(value)", "Tangent of an angle in radians.", arguments => Math.Tan(arguments.Number(0)));
        registry.FunctionSlot(owner, "ArcSine(value)", "Inverse sine in radians.", arguments => Math.Asin(arguments.Number(0)));
        registry.FunctionSlot(owner, "ArcCosine(value)", "Inverse cosine in radians.", arguments => Math.Acos(arguments.Number(0)));
        registry.FunctionSlot(owner, "ArcTangent(value)", "Inverse tangent in radians.", arguments => Math.Atan(arguments.Number(0)));
        registry.FunctionSlot(owner, "ArcTangent2(y, x)", "The angle of a point in radians.", arguments => Math.Atan2(arguments.Number(0), arguments.Number(1)));
        registry.FunctionSlot(owner, "Interpolate(start, end, ratio)", "Linear interpolation.", arguments => arguments.Number(0) + ((arguments.Number(1) - arguments.Number(0)) * arguments.Number(2)));
        registry.FunctionSlot(owner, "IsNotANumber(value)", "Whether the value is the not-a-number value.", arguments => double.IsNaN(arguments.Number(0)));
        registry.FunctionSlot(owner, "Random()", "A number from 0 inclusive to 1 exclusive.", _ => Locked(() => random.NextDouble()));
        registry.FunctionSlot(owner, "RandomInteger(lowest, highest)", "An integer from lowest to highest exclusive.", arguments =>
            arguments.Integer(0) < arguments.Integer(1) ? Locked(() => random.NextInt64(arguments.Integer(0), arguments.Integer(1))) : throw ScriptException.ValueError("The lowest value must be less than the highest"));
        registry.FunctionSlot(owner, "Seed(value)", "Makes Random sequences reproducible.", arguments =>
        {
            long seed = arguments.Integer(0);
            lock (gate)
            {
                random = new Random((int)(seed ^ (seed >> 32)));
            }

            return NullValue.Instance;
        });
        registry.TransientFunctions(owner, ["Absolute", "Sign", "FloorDivide", "Minimum", "Maximum", "Clamp", "Floor", "Ceiling", "Truncate", "Round", "SquareRoot", "Power", "Exponential", "Logarithm", "Sine", "Cosine", "Tangent", "ArcSine", "ArcCosine", "ArcTangent", "ArcTangent2", "Interpolate", "IsNotANumber", "Random", "RandomInteger", "Seed"]);
    }
}
