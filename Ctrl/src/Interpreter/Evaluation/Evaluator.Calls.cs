namespace Markwardt.ControlScript;

internal sealed partial class Evaluator
{
    private ScriptType? BuiltinArgumentType(BuiltinFunction function, int position, string? name)
    {
        IReadOnlyList<BuiltinParameter> parameters = function.Parameters;
        BuiltinParameter? parameter;
        if (name is not null)
        {
            parameter = parameters.FirstOrDefault(candidate => candidate.Name == name && !candidate.IsRest && !candidate.IsNamedCollector);
        }
        else
        {
            int restIndex = parameters.ToList().FindIndex(candidate => candidate.IsRest);
            int index = restIndex >= 0 && position >= restIndex ? restIndex : position;
            parameter = index >= 0 && index < parameters.Count && !parameters[index].IsNamedCollector ? parameters[index] : null;
        }

        if (parameter is null)
        {
            return null;
        }

        if (parameter.TypeName is not null)
        {
            return types.ResolveBuiltin(parameter.TypeName);
        }

        return parameter.Default is EnumerationMember member ? ScriptType.ForEnumeration(member.Type) : null;
    }

    private Func<int, string?, ScriptType?> RecordArgumentType(RecordType record)
        => (position, name) =>
        {
            if (name is not null)
            {
                int named = record.IndexOf(name);
                return named >= 0 ? record.Fields[named].Type : null;
            }

            return position >= 0 && position < record.Fields.Count ? record.Fields[position].Type : null;
        };

    private CallTarget ResolveValue(ScriptValue callee, string name)
    {
        switch (callee)
        {
            case FunctionValue { Callable: ScriptFunction function }:
                return function.Target ??= new CallTarget { Name = function.Name, Invoke = function.Invoke, ExpectedType = function.ExpectedArgumentType };
            case FunctionValue { Callable: TypedCallable typed }:
                CallTarget inner = ResolveValue(new FunctionValue(typed.Inner), name);
                return new CallTarget
                {
                    Name = typed.Name,
                    Invoke = typed.Invoke,
                    ExpectedType = (position, argument) => argument is null && position >= 0 && position < typed.Signature.Parameters.Count ? typed.Signature.Parameters[position] : inner.ExpectedType?.Invoke(position, argument),
                };
            case FunctionValue { Callable: BuiltinCallable builtin }:
                return new CallTarget { Name = builtin.Name, Invoke = builtin.Invoke, ExpectedType = (position, argument) => BuiltinArgumentType(builtin.Function, position, argument) };
            case FunctionValue function:
                return new CallTarget { Name = function.Callable.Name, Invoke = function.Callable.Invoke };
            case RecordType record:
                return new CallTarget { Name = record.Name, Invoke = (arguments, cancellation) => CreateRecord(record, arguments, cancellation), ExpectedType = RecordArgumentType(record) };
            default:
                throw ScriptException.TypeError($"'{name}' is not callable, it is a {callee.TypeName}");
        }
    }

    private CallTarget ResolveMethod(ScriptValue receiver, string name)
    {
        if (receiver is TypeValue type)
        {
            return ResolveValue(operations.GetMember(type, name), $"{type.Name}.{name}");
        }

        BuiltinFunction? method = operations.FindMethod(receiver, name);
        if (method is null)
        {
            return new CallTarget { Name = name, Invoke = (arguments, cancellation) => operations.CallMethod(receiver, name, arguments, cancellation) };
        }

        Func<int, string?, ScriptType?> expected = receiver is RecordValue record && name == "With"
            ? (position, argument) => argument is not null && record.Type.IndexOf(argument) is int field and >= 0 ? record.Type.Fields[field].Type : null
            : (position, argument) => BuiltinArgumentType(method, position, argument);
        return new CallTarget { Name = method.QualifiedName, Invoke = (arguments, cancellation) => method.Invoke(receiver, arguments, cancellation), ExpectedType = expected };
    }

    private string DescribeCallee(ExpressionSyntax callee)
        => callee switch
        {
            NameExpressionSyntax name => name.Name,
            MemberExpressionSyntax member => $"{DescribeCallee(member.Target)}.{member.Name}",
            _ => "value",
        };

    private async ValueTask<ScriptValue> EvalCall(CallExpressionSyntax call, IScriptScope scope, ExecutionFrame frame, ScriptValue? piped)
    {
        CallTarget target;
        if (call.Callee is MemberExpressionSyntax member && !call.IsOptional)
        {
            ScriptValue receiver = await EvalChain(member.Target, scope, frame);
            if (receiver is ShortCircuitValue || (member.IsOptional && receiver is NullValue))
            {
                return ShortCircuitValue.Instance;
            }

            frame.Current = member.Span;
            target = ResolveMethod(receiver, member.Name);
        }
        else
        {
            ScriptValue callee = await EvalChain(call.Callee, scope, frame);
            if (callee is ShortCircuitValue || (call.IsOptional && callee is NullValue))
            {
                return ShortCircuitValue.Instance;
            }

            target = ResolveValue(callee, DescribeCallee(call.Callee));
        }

        CallArguments arguments = await EvalArguments(call.Arguments, scope, frame, target, piped);
        frame.Current = call.Span;
        ThrowIfCancelled(frame);
        return await target.Invoke(arguments, frame.Cancellation);
    }

    private ValueTask<ScriptValue> InvokeValue(ScriptValue callee, CallArguments arguments, SourceSpan span, ExecutionFrame frame)
    {
        CallTarget target = ResolveValue(callee, "value");
        frame.Current = span;
        return target.Invoke(arguments, frame.Cancellation);
    }

    private async ValueTask<CallArguments> EvalArguments(IReadOnlyList<ArgumentSyntax> syntaxes, IScriptScope scope, ExecutionFrame frame, CallTarget target, ScriptValue? piped)
    {
        List<ScriptValue> positional = new(syntaxes.Count + (piped is null ? 0 : 1));
        List<KeyValuePair<string, ScriptValue>> named = [];
        if (piped is not null)
        {
            positional.Add(piped);
        }

        foreach (ArgumentSyntax argument in syntaxes)
        {
            if (argument.Value is SpreadSyntax spread)
            {
                ScriptValue spreadValue = await Eval(spread.Operand, scope, frame);
                if (spreadValue is MapValue or RecordValue)
                {
                    named.AddRange(operations.SpreadMap(spreadValue));
                }
                else
                {
                    positional.AddRange(operations.Iterate(spreadValue));
                }

                continue;
            }

            ScriptType? expected = target.ExpectedType?.Invoke(argument.Name is null ? positional.Count : -1, argument.Name);
            ScriptValue value = argument.Value is not LambdaExpressionSyntax && ContainsImplicit(argument.Value) && (scope.Find("_") is null || !ReachesBare(argument.Value))
                ? new FunctionValue(new ScriptFunction("lambda", [new ParameterSyntax { Name = "_", Span = argument.Value.Span }], null, argument.Value, null, scope, this, types, argument.Value.Span))
                : await Eval(argument.Value, scope, frame, expected);
            if (argument.Name is null)
            {
                positional.Add(value);
            }
            else
            {
                named.Add(new(argument.Name, value));
            }
        }

        return new CallArguments { Positional = positional, Named = named };
    }

    private bool ReachesBare(ExpressionSyntax expression)
        => expression is ImplicitParameterSyntax || (expression is CallExpressionSyntax call && !FindImplicit(call.Callee) && call.Arguments.Any(argument => ReachesBare(argument.Value)));

    private bool ContainsImplicit(ExpressionSyntax expression)
        => implicitCache.GetOrAdd(expression, node => FindImplicit((ExpressionSyntax)node));

    private bool FindImplicit(ExpressionSyntax expression)
        => expression switch
        {
            ImplicitParameterSyntax => true,
            CallExpressionSyntax call => FindImplicit(call.Callee) || call.Arguments.Any(argument => argument.Value is ImplicitParameterSyntax || (argument.Value is CallExpressionSyntax nested && FindImplicit(nested))),
            MemberExpressionSyntax member => FindImplicit(member.Target),
            IndexExpressionSyntax index => FindImplicit(index.Target) || FindImplicit(index.Index),
            SliceExpressionSyntax slice => FindImplicit(slice.Target) || FindImplicit(slice.Range),
            BinaryExpressionSyntax binary => FindImplicit(binary.Left) || FindImplicit(binary.Right),
            UnaryExpressionSyntax unary => FindImplicit(unary.Operand),
            GroupExpressionSyntax group => FindImplicit(group.Inner),
            InlineIfExpressionSyntax conditional => FindImplicit(conditional.Condition) || FindImplicit(conditional.Then) || (conditional.Else is not null && FindImplicit(conditional.Else)),
            IsExpressionSyntax test => FindImplicit(test.Operand),
            ListExpressionSyntax list => list.Elements.Any(FindImplicit),
            RangeExpressionSyntax range => (range.Start is not null && FindImplicit(range.Start)) || (range.End is not null && FindImplicit(range.End)),
            SpreadSyntax spread => FindImplicit(spread.Operand),
            StringLiteralSyntax text => text.Parts.OfType<InterpolationPartSyntax>().Any(part => FindImplicit(part.Expression)),
            CommandLiteralSyntax command => command.Parts.OfType<InterpolationPartSyntax>().Any(part => FindImplicit(part.Expression)),
            _ => false,
        };

    private async ValueTask<ScriptValue> CreateRecord(RecordType record, CallArguments arguments, CancellationToken cancellation = default)
    {
        if (!records.TryGetValue(record, out (RecordSyntax Syntax, IScriptScope Scope) definition))
        {
            return record.Create(arguments);
        }

        List<KeyValuePair<string, ScriptValue>> named = [.. arguments.Named];
        for (int index = arguments.Positional.Count; index < record.Fields.Count; index++)
        {
            RecordField field = record.Fields[index];
            if (named.Exists(pair => pair.Key == field.Name))
            {
                continue;
            }

            RecordFieldSyntax? syntax = definition.Syntax.Fields.FirstOrDefault(candidate => candidate.Name == field.Name);
            if (syntax?.Default is not null)
            {
                named.Add(new(field.Name, await Evaluate(syntax.Default, definition.Scope, field.Type, $"default of {record.Name}.{field.Name}", cancellation)));
            }
        }

        return record.Create(arguments.Positional, named);
    }
}
