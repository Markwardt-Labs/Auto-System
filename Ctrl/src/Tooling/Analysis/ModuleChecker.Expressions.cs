namespace Markwardt.ControlScript;

internal sealed partial class ModuleChecker
{
    private readonly List<ArgumentContext> argumentContexts = [];
    private int shorthandSuppression;

    private ExprResult Visit(ExpressionSyntax expression, StaticType? expected = null, bool forWrite = false)
    {
        switch (expression)
        {
            case NameExpressionSyntax name:
                return ResolveName(name.Name, name.Span, forWrite ? ReferenceKind.Write : ReferenceKind.Read);
            case ImplicitParameterSyntax implicitParameter:
                return VisitImplicit(implicitParameter);
            case EnumerationShorthandSyntax shorthand:
                return ResolveShorthand(shorthand, expected ?? StaticType.Unknown);
            case NullLiteralSyntax:
                return new() { Type = StaticType.Null };
            case BooleanLiteralSyntax:
                return new() { Type = StaticType.Boolean };
            case IntegerLiteralSyntax:
                return new() { Type = StaticType.Integer };
            case FloatLiteralSyntax:
                return new() { Type = StaticType.Float };
            case ColorLiteralSyntax:
                return new() { Type = StaticType.Color };
            case DurationLiteralSyntax:
                return new() { Type = StaticType.Duration };
            case PercentLiteralSyntax:
                return new() { Type = StaticType.Percent };
            case StringLiteralSyntax text:
                return VisitStringParts(text.Parts, StaticType.String);
            case CommandLiteralSyntax command:
                VisitStringParts(command.Parts, StaticType.Command);
                return new() { Type = StaticType.Command };
            case GroupExpressionSyntax group:
                return Visit(group.Inner, expected, forWrite);
            case ListExpressionSyntax list:
                return VisitList(list, expected ?? StaticType.Unknown);
            case UnaryExpressionSyntax unary:
                return VisitUnary(unary);
            case BinaryExpressionSyntax binary:
                return VisitBinary(binary, expected);
            case RangeExpressionSyntax range:
                if (range.Start is not null)
                {
                    Visit(range.Start);
                }

                if (range.End is not null)
                {
                    Visit(range.End);
                }

                return new() { Type = StaticType.Range };
            case IsExpressionSyntax isExpression:
                Visit(isExpression.Operand);
                TypeFromSyntax(isExpression.Type);
                return new() { Type = StaticType.Boolean };
            case InlineIfExpressionSyntax inline:
                return VisitInlineIf(inline, expected);
            case LambdaExpressionSyntax lambda:
                return VisitLambda(lambda, null, expected);
            case SpreadSyntax spread:
                ExprResult spread1 = Visit(spread.Operand);
                return spread1;
            case MemberExpressionSyntax member:
                return VisitMember(member, forWrite);
            case CallExpressionSyntax call:
                return VisitCall(call, expected);
            case IndexExpressionSyntax index:
                ExprResult target = Visit(index.Target);
                Visit(index.Index);
                return new() { Type = IndexedType(target.Type), Tainted = target.Tainted };
            case SliceExpressionSyntax slice:
                ExprResult sliced = Visit(slice.Target);
                Visit(slice.Range);
                return new() { Type = sliced.Type.Kind is StaticTypeKind.List or StaticTypeKind.String ? sliced.Type : StaticType.Unknown, Tainted = sliced.Tainted };
            case BlockExpressionSyntax block:
                return VisitBlockValue(block, expected ?? StaticType.Unknown);
            default:
                return ExprResult.Unknown;
        }
    }

    private StaticType IndexedType(StaticType type)
        => type.Kind switch
        {
            StaticTypeKind.List => type.Element,
            StaticTypeKind.Map => type.Element.OrNull(),
            StaticTypeKind.String => StaticType.String,
            _ => StaticType.Unknown,
        };

    private ExprResult VisitStringParts(IReadOnlyList<StringPartSyntax> parts, StaticType type)
    {
        bool tainted = false;
        foreach (InterpolationPartSyntax part in parts.OfType<InterpolationPartSyntax>())
        {
            ExprResult inner = Visit(part.Expression);
            tainted |= inner.Tainted;
        }

        return new() { Type = type, Tainted = tainted && type == StaticType.String };
    }

    private ExprResult VisitList(ListExpressionSyntax list, StaticType expected)
    {
        StaticType elementExpected = expected.Kind == StaticTypeKind.List ? expected.Element : StaticType.Unknown;
        List<StaticType> types = [];
        bool tainted = false;
        foreach (ExpressionSyntax element in list.Elements)
        {
            ExprResult result = Visit(element, elementExpected);
            tainted |= result.Tainted;
            types.Add(element is SpreadSyntax ? StaticType.Unknown : result.Type);
        }

        StaticType element1 = types.Count > 0 && types.All(type => type.IsKnown && type.Describe() == types[0].Describe() && type.Shape?.Required == types[0].Shape?.Required) ? types[0] : StaticType.Unknown;
        return new() { Type = StaticType.ListOf(element1), Tainted = tainted };
    }

    private ExprResult VisitUnary(UnaryExpressionSyntax unary)
    {
        ExprResult operand = Visit(unary.Operand);
        if (unary.Operator == UnaryOperator.Not)
        {
            CheckCondition(unary.Operand, operand.Type);
            return new() { Type = StaticType.Boolean };
        }

        return new() { Type = operand.Type.Kind is StaticTypeKind.Integer or StaticTypeKind.Float or StaticTypeKind.Duration or StaticTypeKind.Percent ? operand.Type : StaticType.Unknown };
    }

    private ExprResult VisitInlineIf(InlineIfExpressionSyntax inline, StaticType? expected)
    {
        Condition(inline.Condition);
        ExprResult then = Visit(inline.Then, expected);
        ExprResult otherwise = inline.Else is null ? new() { Type = StaticType.Null } : Visit(inline.Else, expected);
        return new() { Type = StaticType.Union(then.Type, otherwise.Type), Tainted = then.Tainted || otherwise.Tainted };
    }

    private ExprResult VisitBinary(BinaryExpressionSyntax binary, StaticType? expected)
    {
        ExprResult left;
        ExprResult right;
        if (binary.Operator == BinaryOperator.Pipe)
        {
            left = Visit(binary.Left);
            right = binary.Right is CallExpressionSyntax piped ? VisitCall(piped, expected, left) : Visit(binary.Right);
            return new() { Type = binary.Right is CallExpressionSyntax ? right.Type : StaticType.Unknown, Tainted = left.Tainted || right.Tainted };
        }

        if (binary.Operator is BinaryOperator.Equal or BinaryOperator.NotEqual && binary.Left is EnumerationShorthandSyntax)
        {
            right = Visit(binary.Right);
            shorthandSuppression += right.Type.IsKnown ? 0 : 1;
            left = Visit(binary.Left, right.Type);
            shorthandSuppression -= right.Type.IsKnown ? 0 : 1;
        }
        else
        {
            left = Visit(binary.Left, binary.Operator is BinaryOperator.Coalesce ? expected : null);
            shorthandSuppression += left.Type.IsKnown ? 0 : 1;
            right = Visit(binary.Right, binary.Operator is BinaryOperator.Equal or BinaryOperator.NotEqual or BinaryOperator.In ? left.Type : binary.Operator == BinaryOperator.Coalesce ? expected : null);
            shorthandSuppression -= left.Type.IsKnown ? 0 : 1;
        }

        if (binary.Operator is BinaryOperator.Equal or BinaryOperator.NotEqual)
        {
            if (left.Type.Kind == StaticTypeKind.Enumeration && right.Type.Kind == StaticTypeKind.String)
            {
                CheckAssignable(left.Type, right.Type, binary.Right, "the comparison");
            }
            else if (right.Type.Kind == StaticTypeKind.Enumeration && left.Type.Kind == StaticTypeKind.String)
            {
                CheckAssignable(right.Type, left.Type, binary.Left, "the comparison");
            }
        }

        bool tainted = left.Tainted || right.Tainted;
        switch (binary.Operator)
        {
            case BinaryOperator.And or BinaryOperator.Or:
                CheckCondition(binary.Left, left.Type);
                CheckCondition(binary.Right, right.Type);
                return new() { Type = StaticType.Boolean };
            case BinaryOperator.Equal or BinaryOperator.NotEqual or BinaryOperator.Less or BinaryOperator.LessOrEqual or BinaryOperator.Greater or BinaryOperator.GreaterOrEqual or BinaryOperator.In:
                return new() { Type = StaticType.Boolean };
            case BinaryOperator.Coalesce:
                return new() { Type = left.Type.IsKnown && right.Type.IsKnown ? StaticType.Union(left.Type.WithoutNull(), right.Type) : StaticType.Unknown, Tainted = tainted };
            case BinaryOperator.Pipe:
                return new() { Type = StaticType.Unknown, Tainted = tainted };
            case BinaryOperator.Add:
                return new() { Type = AddType(binary, left.Type, right.Type), Tainted = tainted };
            default:
                return new() { Type = ArithmeticType(binary.Operator, left.Type, right.Type) };
        }
    }

    private StaticType AddType(BinaryExpressionSyntax binary, StaticType left, StaticType right)
    {
        bool leftString = left.Kind == StaticTypeKind.String;
        bool rightString = right.Kind == StaticTypeKind.String;
        if (leftString && rightString)
        {
            return StaticType.String;
        }

        if (leftString && right.IsKnown && right.Kind != StaticTypeKind.Union)
        {
            CheckStringMix(binary, right);
            return StaticType.String;
        }

        if (rightString && left.IsKnown && left.Kind != StaticTypeKind.Union)
        {
            CheckStringMix(binary, left);
            return StaticType.String;
        }

        return ArithmeticType(BinaryOperator.Add, left, right);
    }

    private void CheckStringMix(ExpressionSyntax node, StaticType other)
    {
        if (node is not BinaryExpressionSyntax binary)
        {
            Error(codes.MixedTypes, $"a string cannot be combined with {other.Describe()}", parsed.Extent(node), "interpolate the value into the string instead");
            return;
        }

        SourceSpan span = parsed.Extent(binary);
        List<DiagnosticFix> fixes = [];
        if (binary.Left is StringLiteralSyntax { IsRaw: false } leftText && leftText.Parts.All(part => part is TextPartSyntax) && IsSimple(binary.Right))
        {
            string inner = parsed.Slice(leftText.Span.Start.Offset + 1, parsed.End(leftText) - 1);
            fixes.Add(Replace("interpolate the value", span, $"\"{inner}{{{parsed.Slice(binary.Right.Span.Start.Offset, parsed.End(binary.Right))}}}\""));
        }
        else if (binary.Right is StringLiteralSyntax { IsRaw: false } rightText && rightText.Parts.All(part => part is TextPartSyntax) && IsSimple(binary.Left))
        {
            string inner = parsed.Slice(rightText.Span.Start.Offset + 1, parsed.End(rightText) - 1);
            fixes.Add(Replace("interpolate the value", span, $"\"{{{parsed.Slice(binary.Left.Span.Start.Offset, parsed.End(binary.Left))}}}{inner}\""));
        }

        Error(codes.MixedTypes, $"a string cannot be added to {other.Describe()}", span, "write the value inside the string, as \"Total: {count}\"", fixes);
    }

    private bool IsSimple(ExpressionSyntax expression)
        => expression is NameExpressionSyntax or MemberExpressionSyntax or IndexExpressionSyntax or CallExpressionSyntax or IntegerLiteralSyntax or FloatLiteralSyntax or BooleanLiteralSyntax;

    private StaticType ArithmeticType(BinaryOperator op, StaticType left, StaticType right)
    {
        bool numeric = left.Kind is StaticTypeKind.Integer or StaticTypeKind.Float && right.Kind is StaticTypeKind.Integer or StaticTypeKind.Float;
        if (numeric)
        {
            if (op == BinaryOperator.Divide)
            {
                return StaticType.Float;
            }

            return left.Kind == StaticTypeKind.Integer && right.Kind == StaticTypeKind.Integer ? StaticType.Integer : StaticType.Float;
        }

        if (op is BinaryOperator.Add or BinaryOperator.Subtract && left.Kind == StaticTypeKind.Duration && right.Kind == StaticTypeKind.Duration)
        {
            return StaticType.Duration;
        }

        if (op == BinaryOperator.Add && left.Kind == StaticTypeKind.List && right.Kind == StaticTypeKind.List)
        {
            return left;
        }

        return StaticType.Unknown;
    }

    private ExprResult VisitImplicit(ImplicitParameterSyntax parameter)
    {
        if (argumentContexts.Count == 0)
        {
            Error(codes.BadImplicitParameter, "'_' can only be used inside the argument of a call", parameter.Span, "write a lambda such as 'item => item.Name' instead");
            return ExprResult.Unknown;
        }

        ArgumentContext context = argumentContexts[^1];
        context.Owned++;
        if (context.IsLambda)
        {
            Error(codes.BadImplicitParameter, "'_' cannot be used inside an argument that is written as a lambda", parameter.Span, "name the parameter of the lambda and use it instead");
        }

        return new() { Type = context.ItemType };
    }

    private ExprResult VisitLambda(LambdaExpressionSyntax lambda, IReadOnlyList<StaticType>? parameterTypes, StaticType? expected = null)
    {
        FunctionShape? wanted = ShapeOf(expected);
        parameterTypes ??= wanted?.Parameters;
        List<StaticType> declared = [];
        Push();
        List<ArgumentContext> savedContexts = [.. argumentContexts];
        argumentContexts.Clear();
        for (int index = 0; index < lambda.Parameters.Count; index++)
        {
            ParameterSyntax parameter = lambda.Parameters[index];
            SourceSpan span = TextSpan(parameter.Span.Start.Offset + (parameter.IsRest ? 3 : 0), parameter.Name.Length);
            Symbol symbol = Declare(scope, parameter.Name, SymbolKind.Binding, span, parameter);
            symbol.Type = parameter.Type is not null ? TypeFromSyntax(parameter.Type) : parameterTypes is not null && index < parameterTypes.Count ? parameterTypes[index] : StaticType.Unknown;
            CheckCasing(symbol, camel: true, "a lambda parameter");
            declared.Add(parameter.Type is null ? StaticType.Unknown : symbol.Type);
        }

        ExprResult body = Visit(lambda.Body, wanted?.Return);
        argumentContexts.AddRange(savedContexts);
        Pop();
        bool rest = lambda.Parameters.Any(parameter => parameter.IsRest);
        FunctionShape shape = new()
        {
            Parameters = rest ? [.. declared.Take(declared.Count - 1)] : declared,
            Rest = rest ? StaticType.Unknown : null,
            Required = lambda.Parameters.Count(parameter => parameter.Default is null && !parameter.IsRest),
            Return = body.Type,
        };
        return new() { Type = StaticType.FunctionOf(shape), Tainted = body.Tainted };
    }

    private ExprResult ResolveShorthand(EnumerationShorthandSyntax shorthand, StaticType expected)
    {
        SourceSpan span = TextSpan(shorthand.Span.Start.Offset + 1, shorthand.Name.Length);
        List<StaticType> candidates = [.. (expected.Kind == StaticTypeKind.Union ? expected.Arguments : [expected]).Where(IsEnumerationType)];
        if (candidates.Count > 0)
        {
            foreach (StaticType candidate in candidates)
            {
                IReadOnlyList<string> members = EnumerationMemberNames(candidate);
                if (members.Contains(shorthand.Name))
                {
                    if (DeclarationOf(candidate) is { Kind: SymbolKind.Enumeration } declared && declared.Members.TryGetValue(shorthand.Name, out Symbol? member))
                    {
                        AddReference(member, span, ReferenceKind.Read);
                    }

                    return new() { Type = candidate };
                }
            }

            StaticType first = candidates[0];
            IReadOnlyList<string> all = [.. candidates.SelectMany(EnumerationMemberNames)];
            IReadOnlyList<string> near = all.Nearest(shorthand.Name);
            Error(codes.UnknownMember, $"{first.Name} has no member '{shorthand.Name}'", span, DidYouMean(near) ?? $"the members are {string.Join(", ", all)}", Suggest(near, span, shorthand.Name));
            return new() { Type = first };
        }

        if (expected.IsKnown && expected.Kind != StaticTypeKind.Unknown)
        {
            if (shorthandSuppression == 0)
            {
                List<string> declaring = ShorthandOwners(shorthand.Name);
                Error(
                    codes.UnresolvedShorthand,
                    $"'.{shorthand.Name}' cannot be resolved: {expected.Describe()} is not an enumeration",
                    shorthand.Span,
                    declaring.Count == 0 ? "write the value this position expects" : $"write the value this position expects, or the long form: {string.Join(", ", declaring.Take(6).Select(owner => $"{owner}.{shorthand.Name}"))}");
            }

            return ExprResult.Unknown;
        }

        List<string> owners = ShorthandOwners(shorthand.Name);
        if (shorthandSuppression > 0 && owners.Count > 0)
        {
            if (owners.Count == 1)
            {
                if (scope.Lookup(owners[0])?.Resolved is { Kind: SymbolKind.Enumeration } declared && declared.Members.TryGetValue(shorthand.Name, out Symbol? member))
                {
                    AddReference(member, span, ReferenceKind.Read);
                }

                return new() { Type = StaticType.EnumerationOf(owners[0]) };
            }

            return ExprResult.Unknown;
        }

        Error(
            codes.UnresolvedShorthand,
            $"cannot tell which enumeration '.{shorthand.Name}' belongs to",
            shorthand.Span,
            owners.Count == 0 ? "no enumeration has this member; write the full name such as Page.Overview" : $"write the long form: {string.Join(", ", owners.Take(6).Select(owner => $"{owner}.{shorthand.Name}"))}",
            owners.Count == 1 ? [Replace($"use {owners[0]}.{shorthand.Name}", shorthand.Span, $"{owners[0]}.{shorthand.Name}")] : []);
        return ExprResult.Unknown;
    }

    private List<string> ShorthandOwners(string member)
    {
        List<string> owners = [.. registry.Enumerations.Where(enumeration => enumeration.Find(member) is not null).Select(enumeration => enumeration.Name)];
        owners.AddRange(moduleScope.Symbols.Values.Select(candidate => candidate.Resolved).Where(candidate => candidate.Kind == SymbolKind.Enumeration && candidate.Members.ContainsKey(member)).Select(candidate => candidate.Name));
        return [.. owners.Distinct().Order(StringComparer.Ordinal)];
    }

    private StaticType ExpectedFor(string typeName, string property)
    {
        if (property == "Permissions")
        {
            return StaticType.ListOf(StaticType.EnumerationOf("Permission"));
        }

        if (property == "Buttons")
        {
            return StaticType.ListOf(StaticType.EnumerationOf("WindowButton"));
        }

        return typeName switch
        {
            "Boolean" => StaticType.Boolean,
            "Number" => StaticType.Number,
            "Integer" => StaticType.Integer,
            "String" => StaticType.String,
            "List" => StaticType.ListOf(StaticType.Unknown),
            "Length" => StaticType.Union(StaticType.Number, StaticType.Percent, StaticType.EnumerationOf("SizeMode")),
            "FontWeight" => StaticType.Union(StaticType.Number, StaticType.EnumerationOf("FontWeight")),
            "Any" => StaticType.Unknown,
            _ => registry.FindEnumeration(typeName) is not null || library.EnumerationMembers(typeName) is not null || scope.Lookup(typeName)?.Resolved.Kind == SymbolKind.Enumeration ? StaticType.EnumerationOf(typeName) : StaticType.Unknown,
        };
    }

    private void CheckAssignable(StaticType expected, StaticType actual, ExpressionSyntax node, string what)
    {
        if (!expected.IsKnown || !actual.IsKnown || expected.Accepts(actual))
        {
            return;
        }

        SourceSpan span = parsed.Extent(node);
        string hint = "convert the value or change the annotation";
        List<DiagnosticFix> fixes = [];
        if (expected.Kind == StaticTypeKind.Enumeration && actual.Kind == StaticTypeKind.String)
        {
            IReadOnlyList<string> members = EnumerationMemberNames(expected);
            string? text = node is StringLiteralSyntax { Parts: [TextPartSyntax single] } ? single.Text : null;
            string? match = text is null ? null : members.FirstOrDefault(member => string.Equals(member, text, StringComparison.OrdinalIgnoreCase)) ?? members.Nearest(text).FirstOrDefault();
            hint = match is null ? $"use a member of {expected.Name}: {string.Join(", ", members.Take(6))}" : $"use the member {expected.Name}.{match}";
            if (match is not null)
            {
                fixes.Add(Replace($"use {expected.Name}.{match}", span, $"{expected.Name}.{match}"));
            }
        }

        else if (ShapeOf(expected) is { } wanted && ShapeOf(actual) is { } given)
        {
            hint = wanted.Mismatch(given) ?? hint;
        }

        Error(codes.TypeMismatch, $"expected {expected.Describe()}, found {actual.Describe()} for {what}", span, hint, fixes);
    }

    private sealed class ArgumentContext(StaticType itemType, bool isLambda)
    {
        public StaticType ItemType { get; } = itemType;

        public bool IsLambda { get; } = isLambda;

        public int Owned { get; set; }

        public bool DescendantOwned { get; set; }
    }
}
