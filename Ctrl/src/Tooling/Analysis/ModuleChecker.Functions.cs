namespace Markwardt.ControlScript;

internal sealed partial class ModuleChecker
{
    /// <summary>
    /// Builds the type of a function declared by the script, from its resolved parameter and return types.
    /// </summary>
    /// <param name="function">The function symbol.</param>
    /// <returns>The type.</returns>
    private StaticType DeclaredFunctionType(Symbol function)
    {
        if (function.Syntax is not FunctionDeclarationSyntax syntax)
        {
            return StaticType.Function;
        }

        List<StaticType> positional = [.. syntax.Parameters.TakeWhile(parameter => !parameter.IsRest).Select(parameter => function.Members.GetValueOrDefault(parameter.Name)?.Type ?? StaticType.Unknown)];
        ParameterSyntax? rest = syntax.Parameters.FirstOrDefault(parameter => parameter.IsRest);
        return StaticType.FunctionOf(new()
        {
            Parameters = positional,
            Rest = rest is null ? null : function.Members.GetValueOrDefault(rest.Name) is { } symbol && rest.Type is not null ? symbol.Type : StaticType.Unknown,
            Required = syntax.Parameters.Count(parameter => parameter.Default is null && !parameter.IsRest),
            Return = function.Type,
        });
    }

    /// <summary>
    /// Builds the type of a built-in function used as a value.
    /// </summary>
    /// <param name="function">The built-in function.</param>
    /// <returns>The type.</returns>
    private StaticType BuiltinFunctionType(BuiltinFunction function)
        => StaticType.FunctionOf(new()
        {
            Parameters = [.. function.Parameters.TakeWhile(parameter => !parameter.IsRest && !parameter.IsNamedOnly && !parameter.IsNamedCollector).Select(_ => StaticType.Unknown)],
            Rest = function.Parameters.Any(parameter => parameter.IsRest) ? StaticType.Unknown : null,
            Required = function.Parameters.Count(parameter => parameter is { IsRequired: true, IsRest: false, IsNamedCollector: false }),
            Return = StaticType.Unknown,
        });

    /// <summary>
    /// Finds the one function signature a value of an expected type can have.
    /// </summary>
    /// <param name="type">The type, which may be nullable or a union.</param>
    /// <returns>The shape, or null when there is none or more than one.</returns>
    private FunctionShape? ShapeOf(StaticType? type)
    {
        if (type is null)
        {
            return null;
        }

        List<StaticType> functions = [.. (type.Kind == StaticTypeKind.Union ? type.Arguments : [type]).Where(member => member.Kind == StaticTypeKind.Function)];
        return functions is [{ Shape: { } shape }] ? shape : null;
    }

    private bool ExpectsFunction(StaticType type)
        => type.Kind == StaticTypeKind.Function || (type.Kind == StaticTypeKind.Union && type.Arguments.Any(member => member.Kind == StaticTypeKind.Function));

    /// <summary>
    /// Tells whether an expression uses <c>_</c> for itself rather than in the arguments of a call inside it, which makes it a function when it is an argument.
    /// </summary>
    /// <param name="node">The expression.</param>
    /// <returns>True when it does.</returns>
    private bool UsesImplicitParameter(SyntaxNode node)
        => node switch
        {
            ImplicitParameterSyntax => true,
            LambdaExpressionSyntax => false,
            CallExpressionSyntax call => UsesImplicitParameter(call.Callee),
            _ => services.Walker.Children(node).Any(UsesImplicitParameter),
        };

    /// <summary>
    /// Matches the arguments of a call through a value annotated with a function type, which lists only the types a caller passes.
    /// </summary>
    /// <param name="shape">The annotated shape.</param>
    /// <param name="call">The call.</param>
    /// <param name="piped">Whether a value is piped in as the first argument.</param>
    /// <returns>Each argument with the parameter it fills.</returns>
    private List<(ArgumentSyntax Argument, SigParam? Param)> BindTypedArguments(FunctionShape shape, CallExpressionSyntax call, ExprResult? piped)
    {
        int index = piped is null ? 0 : 1;
        int count = index + call.Arguments.Count;
        bool spread = call.Arguments.Any(argument => argument.Value is SpreadSyntax);
        if (!spread && count != shape.Parameters.Count)
        {
            string expected = shape.Parameters.Count == 1 ? "1 argument" : $"{shape.Parameters.Count} arguments";
            Error(codes.BadArguments, $"the function takes {expected} by its type, but {count} {(count == 1 ? "is" : "are")} given", call.Span, $"its type is {StaticType.FunctionOf(shape).Describe()}");
        }

        List<(ArgumentSyntax, SigParam?)> bound = [];
        bool aligned = true;
        foreach (ArgumentSyntax argument in call.Arguments)
        {
            aligned &= argument.Value is not SpreadSyntax && argument.Name is null;
            SigParam? param = aligned && index < shape.Parameters.Count ? new((index + 1).ToString(CultureInfo.InvariantCulture), shape.Parameters[index], true, false, false, null) : null;
            bound.Add((argument, param));
            index++;
        }

        if (piped is not null && shape.Parameters.Count > 0 && !shape.Parameters[0].Accepts(piped.Type))
        {
            Error(codes.TypeMismatch, $"expected {shape.Parameters[0].Describe()}, found {piped.Type.Describe()} for the piped argument", call.Span, "convert the value or change the annotation");
        }

        return bound;
    }
}
