namespace Markwardt.ControlScript;

internal sealed partial class Evaluator
{
    private ScriptException UnknownName(string name, IScriptScope scope)
        => ScriptException.ReferenceError($"Unknown name '{name}'.{scope.VisibleNames.DidYouMean(name)}");

    private ValueTask<ScriptValue> Eval(ExpressionSyntax expression, IScriptScope scope, ExecutionFrame frame, ScriptType? expected = null)
    {
        switch (expression)
        {
            case LiteralSyntax literal:
                return EvalLiteral(literal, scope, frame);
            case NameExpressionSyntax name:
                return new((scope.Find(name.Name) ?? throw UnknownName(name.Name, scope)).Read());
            case ImplicitParameterSyntax:
                return new((scope.Find("_") ?? throw ScriptException.ReferenceError("'_' is only valid as an argument of a call")).Read());
            case GroupExpressionSyntax group:
                return Eval(group.Inner, scope, frame, expected);
            case BinaryExpressionSyntax binary:
                return EvalBinary(binary, scope, frame, expected);
            case UnaryExpressionSyntax unary:
                return EvalUnary(unary, scope, frame);
            case CallExpressionSyntax or MemberExpressionSyntax or IndexExpressionSyntax or SliceExpressionSyntax:
                return EvalPostfix(expression, scope, frame);
            case LambdaExpressionSyntax lambda:
                return new(new FunctionValue(new ScriptFunction("lambda", lambda.Parameters, null, lambda.Body, null, scope, this, types, lambda.Span) { ExpectedResult = expected?.CallbackSignature?.ReturnType }));
            case ListExpressionSyntax list:
                return EvalList(list, scope, frame, expected);
            case InlineIfExpressionSyntax conditional:
                return EvalInlineIf(conditional, scope, frame, expected);
            case IsExpressionSyntax test:
                return EvalIs(test, scope, frame);
            case RangeExpressionSyntax range:
                return EvalRange(range, scope, frame);
            case BlockExpressionSyntax block:
                return EvalBlock(block, scope, frame, expected);
            case EnumerationShorthandSyntax shorthand:
                return new(ResolveShorthand(expected, shorthand.Name));
            case SpreadSyntax:
                throw ScriptException.TypeError("A spread is only valid in a list or an argument list");
            default:
                throw ScriptException.UnsupportedError($"Cannot evaluate {expression.GetType().Name}");
        }
    }

    private ValueTask<ScriptValue> EvalLiteral(LiteralSyntax literal, IScriptScope scope, ExecutionFrame frame)
        => literal switch
        {
            StringLiteralSyntax text when text.Parts.Any(part => part is InterpolationPartSyntax) => EvalInterpolated(text, scope, frame),
            CommandLiteralSyntax command => EvalCommand(command, scope, frame),
            _ => new(EvaluateLiteral(literal)),
        };

    /// <inheritdoc />
    public ScriptValue EvaluateLiteral(LiteralSyntax literal)
        => literal switch
        {
            IntegerLiteralSyntax integer => new IntegerValue(integer.Value),
            FloatLiteralSyntax number => new NumberValue(number.Value),
            BooleanLiteralSyntax boolean => ConditionValue.Of(boolean.Value),
            NullLiteralSyntax => NullValue.Instance,
            StringLiteralSyntax text => new TextValue(string.Concat(text.Parts.OfType<TextPartSyntax>().Select(part => part.Text))),
            ColorLiteralSyntax color => new ColorValue(color.Red, color.Green, color.Blue, color.Alpha),
            DurationLiteralSyntax duration => new DurationValue((long)(duration.Amount * DurationValue.UnitNanoseconds[UnitKey(duration.Unit)])),
            PercentLiteralSyntax percent => new PercentValue((double)percent.Value),
            _ => throw ScriptException.UnsupportedError($"The literal {literal.GetType().Name} needs a scope to evaluate"),
        };

    private string UnitKey(DurationUnit unit)
        => unit switch
        {
            DurationUnit.Milliseconds => "millisecond",
            DurationUnit.Seconds => "second",
            DurationUnit.Minutes => "minute",
            DurationUnit.Hours => "hour",
            _ => "day",
        };

    private async ValueTask<ScriptValue> EvalInterpolated(StringLiteralSyntax text, IScriptScope scope, ExecutionFrame frame)
    {
        StringBuilder builder = new();
        foreach (StringPartSyntax part in text.Parts)
        {
            switch (part)
            {
                case TextPartSyntax literal:
                    builder.Append(literal.Text);
                    break;
                case InterpolationPartSyntax interpolation:
                    builder.Append((await Eval(interpolation.Expression, scope, frame)).ToText());
                    break;
            }
        }

        return new TextValue(builder.ToString());
    }

    private async ValueTask<ScriptValue> EvalCommand(CommandLiteralSyntax command, IScriptScope scope, ExecutionFrame frame)
    {
        StringBuilder builder = new();
        foreach (StringPartSyntax part in command.Parts)
        {
            switch (part)
            {
                case TextPartSyntax literal:
                    builder.Append(literal.Text);
                    break;
                case InterpolationPartSyntax { IsRaw: true } raw:
                    builder.Append((await Eval(raw.Expression, scope, frame)).ToText());
                    break;
                case InterpolationPartSyntax interpolation:
                    builder.Append(QuoteForShell(await Eval(interpolation.Expression, scope, frame)));
                    break;
            }
        }

        return new CommandValue(builder.ToString());
    }

    private string QuoteForShell(ScriptValue value)
        => value switch
        {
            NullValue => throw ScriptException.ValueError("A null value cannot be inserted into a command; use {!...} for raw text"),
            ListValue list => string.Join(' ', list.Items.Select(item => item is ListValue or MapValue or NullValue ? throw ScriptException.TypeError($"A list in a command may hold strings and numbers, not {item.TypeName}") : QuoteWord(item.ToText()))),
            MapValue or RecordValue => throw ScriptException.TypeError($"A {value.TypeName} cannot be inserted into a command"),
            _ => QuoteWord(value.ToText()),
        };

    private string QuoteWord(string text)
        => "'" + text.Replace("'", "'\\''", StringComparison.Ordinal) + "'";

    private async ValueTask<ScriptValue> EvalUnary(UnaryExpressionSyntax unary, IScriptScope scope, ExecutionFrame frame)
    {
        ScriptValue operand = await Eval(unary.Operand, scope, frame);
        frame.Current = unary.Span;
        return unary.Operator == UnaryOperator.Negate ? operations.Negate(operand) : ConditionValue.Of(!operations.IsTrue(operand));
    }

    private bool IsShorthand(ExpressionSyntax expression)
        => expression is EnumerationShorthandSyntax || (expression is GroupExpressionSyntax group && IsShorthand(group.Inner));

    private ScriptType? TypeOfMember(ScriptValue value)
        => value is EnumerationMember member ? ScriptType.ForEnumeration(member.Type) : null;

    private async ValueTask<ScriptValue> EvalBinary(BinaryExpressionSyntax binary, IScriptScope scope, ExecutionFrame frame, ScriptType? expected)
    {
        switch (binary.Operator)
        {
            case BinaryOperator.And:
                return ConditionValue.Of(operations.IsTrue(await Eval(binary.Left, scope, frame)) && operations.IsTrue(await Eval(binary.Right, scope, frame)));
            case BinaryOperator.Or:
                return ConditionValue.Of(operations.IsTrue(await Eval(binary.Left, scope, frame)) || operations.IsTrue(await Eval(binary.Right, scope, frame)));
            case BinaryOperator.Coalesce:
                ScriptValue first = await Eval(binary.Left, scope, frame, expected);
                return first is NullValue ? await Eval(binary.Right, scope, frame, expected) : first;
            case BinaryOperator.Pipe:
                return await EvalPipe(binary, scope, frame);
            case BinaryOperator.Equal or BinaryOperator.NotEqual:
                ScriptValue left;
                ScriptValue right;
                if (IsShorthand(binary.Left) && !IsShorthand(binary.Right))
                {
                    right = await Eval(binary.Right, scope, frame);
                    left = await Eval(binary.Left, scope, frame, TypeOfMember(right));
                }
                else
                {
                    left = await Eval(binary.Left, scope, frame);
                    right = await Eval(binary.Right, scope, frame, TypeOfMember(left));
                }

                return ConditionValue.Of(operations.Equal(left, right) == (binary.Operator == BinaryOperator.Equal));
        }

        ScriptValue leftValue = await Eval(binary.Left, scope, frame);
        ScriptValue rightValue = await Eval(binary.Right, scope, frame);
        frame.Current = binary.Span;
        return binary.Operator switch
        {
            BinaryOperator.Add => operations.Add(leftValue, rightValue),
            BinaryOperator.Subtract => operations.Subtract(leftValue, rightValue),
            BinaryOperator.Multiply => operations.Multiply(leftValue, rightValue),
            BinaryOperator.Divide => operations.Divide(leftValue, rightValue),
            BinaryOperator.Remainder => operations.Remainder(leftValue, rightValue),
            BinaryOperator.Power => operations.Power(leftValue, rightValue),
            BinaryOperator.Less => ConditionValue.Of(operations.Less(leftValue, rightValue)),
            BinaryOperator.LessOrEqual => ConditionValue.Of(operations.LessOrEqual(leftValue, rightValue)),
            BinaryOperator.Greater => ConditionValue.Of(operations.Greater(leftValue, rightValue)),
            BinaryOperator.GreaterOrEqual => ConditionValue.Of(operations.GreaterOrEqual(leftValue, rightValue)),
            BinaryOperator.In => ConditionValue.Of(operations.Contains(leftValue, rightValue)),
            _ => throw ScriptException.UnsupportedError($"The operator {binary.Operator} is not supported"),
        };
    }

    private async ValueTask<ScriptValue> EvalPipe(BinaryExpressionSyntax pipe, IScriptScope scope, ExecutionFrame frame)
    {
        ScriptValue input = await Eval(pipe.Left, scope, frame);
        ExpressionSyntax target = pipe.Right is GroupExpressionSyntax group ? group.Inner : pipe.Right;
        if (target is CallExpressionSyntax call)
        {
            ScriptValue result = await EvalCall(call, scope, frame, input);
            return result is ShortCircuitValue ? NullValue.Instance : result;
        }

        ScriptValue callee = await Eval(target, scope, frame);
        return await InvokeValue(callee, CallArguments.Of(input), target.Span, frame);
    }

    private async ValueTask<ScriptValue> EvalInlineIf(InlineIfExpressionSyntax conditional, IScriptScope scope, ExecutionFrame frame, ScriptType? expected)
    {
        if (operations.IsTrue(await Eval(conditional.Condition, scope, frame)))
        {
            return await Eval(conditional.Then, scope, frame, expected);
        }

        return conditional.Else is null ? NullValue.Instance : await Eval(conditional.Else, scope, frame, expected);
    }

    private async ValueTask<ScriptValue> EvalIs(IsExpressionSyntax test, IScriptScope scope, ExecutionFrame frame)
    {
        ScriptValue value = await Eval(test.Operand, scope, frame);
        return ConditionValue.Of(operations.IsType(value, ResolveType(test.Type, scope)));
    }

    private async ValueTask<ScriptValue> EvalRange(RangeExpressionSyntax range, IScriptScope scope, ExecutionFrame frame)
    {
        ScriptValue start = range.Start is null ? NullValue.Instance : await Eval(range.Start, scope, frame);
        ScriptValue end = range.End is null ? NullValue.Instance : await Eval(range.End, scope, frame);
        return operations.MakeRange(start, end, range.IsInclusive);
    }

    private async ValueTask<ScriptValue> EvalBlock(BlockExpressionSyntax block, IScriptScope scope, ExecutionFrame frame, ScriptType? expected)
    {
        Flow flow = await ExecBlock(block.Statements, scope.CreateChild(), frame, expected, true);
        return flow.IsNormal ? flow.Value : throw new FlowSignalException(flow);
    }

    private ScriptType? ExpectedElement(ScriptType? expected)
    {
        if (expected is null)
        {
            return null;
        }

        return expected.Kind switch
        {
            ScriptTypeKind.List => expected.Element,
            ScriptTypeKind.Nullable => ExpectedElement(expected.Element),
            ScriptTypeKind.Union => expected.Members.Select(ExpectedElement).FirstOrDefault(element => element is not null),
            _ => null,
        };
    }

    private async ValueTask<ScriptValue> EvalList(ListExpressionSyntax list, IScriptScope scope, ExecutionFrame frame, ScriptType? expected)
    {
        ScriptType? element = ExpectedElement(expected);
        ListValue result = new();
        foreach (ExpressionSyntax item in list.Elements)
        {
            if (item is SpreadSyntax spread)
            {
                result.Items.AddRange(operations.Iterate(await Eval(spread.Operand, scope, frame)));
            }
            else
            {
                result.Items.Add(await Eval(item, scope, frame, element));
            }
        }

        return result;
    }

    private ScriptValue ResolveShorthand(ScriptType? expected, string name)
    {
        List<EnumerationType> candidates = [];
        CollectEnumerations(expected, candidates);
        if (candidates.Count == 0)
        {
            throw ScriptException.ValueError($"The member '.{name}' cannot be resolved because no enumeration is expected here; write the qualified form, such as Type.{name}");
        }

        List<EnumerationMember> matches = [.. candidates.Select(candidate => candidate.Find(name)).OfType<EnumerationMember>()];
        if (matches.Count == 1)
        {
            return matches[0];
        }

        if (matches.Count > 1)
        {
            throw ScriptException.ValueError($"The member '.{name}' is ambiguous between {string.Join(", ", candidates.Select(candidate => candidate.Name))}");
        }

        throw ScriptException.ValueError($"{string.Join(" or ", candidates.Select(candidate => candidate.Name))} has no member '{name}'.{candidates.SelectMany(candidate => candidate.Members.Select(member => member.Name)).DidYouMean(name)}");
    }

    private void CollectEnumerations(ScriptType? type, List<EnumerationType> found)
    {
        if (type is null)
        {
            return;
        }

        switch (type.Kind)
        {
            case ScriptTypeKind.Enumeration when type.Enumeration is not null:
                found.Add(type.Enumeration);
                break;
            case ScriptTypeKind.Nullable:
                CollectEnumerations(type.Element, found);
                break;
            case ScriptTypeKind.Union:
                foreach (ScriptType member in type.Members)
                {
                    CollectEnumerations(member, found);
                }

                break;
        }
    }

    private async ValueTask<ScriptValue> EvalPostfix(ExpressionSyntax expression, IScriptScope scope, ExecutionFrame frame)
    {
        ScriptValue value = await EvalChain(expression, scope, frame);
        return value is ShortCircuitValue ? NullValue.Instance : value;
    }

    private ValueTask<ScriptValue> EvalChain(ExpressionSyntax expression, IScriptScope scope, ExecutionFrame frame)
        => expression switch
        {
            MemberExpressionSyntax member => EvalMember(member, scope, frame),
            IndexExpressionSyntax index => EvalIndex(index, scope, frame),
            SliceExpressionSyntax slice => EvalSlice(slice, scope, frame),
            CallExpressionSyntax call => EvalCall(call, scope, frame, null),
            _ => Eval(expression, scope, frame),
        };

    private async ValueTask<ScriptValue> EvalMember(MemberExpressionSyntax member, IScriptScope scope, ExecutionFrame frame)
    {
        ScriptValue target = await EvalChain(member.Target, scope, frame);
        if (target is ShortCircuitValue || (member.IsOptional && target is NullValue))
        {
            return ShortCircuitValue.Instance;
        }

        frame.Current = member.Span;
        return operations.GetMember(target, member.Name);
    }

    private async ValueTask<ScriptValue> EvalIndex(IndexExpressionSyntax index, IScriptScope scope, ExecutionFrame frame)
    {
        ScriptValue target = await EvalChain(index.Target, scope, frame);
        if (target is ShortCircuitValue || (index.IsOptional && target is NullValue))
        {
            return ShortCircuitValue.Instance;
        }

        ScriptValue key = await Eval(index.Index, scope, frame);
        frame.Current = index.Span;
        return operations.Index(target, key);
    }

    private async ValueTask<ScriptValue> EvalSlice(SliceExpressionSyntax slice, IScriptScope scope, ExecutionFrame frame)
    {
        ScriptValue target = await EvalChain(slice.Target, scope, frame);
        if (target is ShortCircuitValue || (slice.IsOptional && target is NullValue))
        {
            return ShortCircuitValue.Instance;
        }

        ScriptValue range = await EvalRange(slice.Range, scope, frame);
        frame.Current = slice.Span;
        return operations.Index(target, range);
    }
}
