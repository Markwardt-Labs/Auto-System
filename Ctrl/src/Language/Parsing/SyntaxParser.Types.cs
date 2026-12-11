namespace Markwardt.ControlScript;

internal sealed partial class SyntaxParser
{
    private IReadOnlyList<ParameterSyntax> ParseParameters()
    {
        ExpectOperator("(", "'(' to start the parameter list");
        ParserContext saved = Enter(0);
        List<ParameterSyntax> parameters = [];

        while (!IsOperator(")"))
        {
            parameters.Add(ParseParameter());

            if (IsOperator(",") || Current.Kind == SyntaxTokenKind.NewLine)
            {
                Advance();
                continue;
            }

            break;
        }

        ExpectOperator(")");
        Leave(saved);
        return parameters;
    }

    private ParameterSyntax ParseParameter()
    {
        if (IsOperator("..."))
        {
            SyntaxToken dots = Advance();
            SyntaxToken rest = ExpectName("a rest parameter name");
            TypeSyntax? restType = null;

            if (IsOperator(":"))
            {
                Advance();
                restType = ParseType();
                RejectArrowAfterType(restType);
            }

            return new() { Span = SpanFrom(dots), Name = rest.Text, IsRest = true, Type = restType, Documentation = dots.Documentation };
        }

        SyntaxToken name = ExpectName("a parameter name");
        TypeSyntax? type = null;
        ExpressionSyntax? defaultValue = null;

        if (IsOperator(":"))
        {
            Advance();
            type = ParseType();
            RejectArrowAfterType(type);
        }

        if (IsOperator("="))
        {
            Advance();
            defaultValue = ParseExpression();
        }

        return new() { Span = SpanFrom(name), Name = name.Text, Type = type, Default = defaultValue, Documentation = name.Documentation };
    }

    private TypeSyntax ParseType()
    {
        SyntaxToken start = Current;
        List<TypeSyntax> members = [ParseTypeAtom()];

        while (IsOperator("|") && StartsUnionMember(Peek()))
        {
            Advance();
            members.Add(ParseTypeAtom());
        }

        return members.Count == 1 ? members[0] : new UnionTypeSyntax { Span = SpanFrom(start), Members = members };
    }

    private bool StartsUnionMember(SyntaxToken token)
        => IsNameToken(token) || IsOperator(token, "(");

    private TypeSyntax ParseTypeAtom()
    {
        if (IsOperator("("))
        {
            return ParseGroupType();
        }

        if (IsName("Function"))
        {
            SyntaxToken next = Peek();

            if (IsOperator(next, "(") && !next.HasSpaceBefore)
            {
                return ParseFunctionType();
            }
        }

        return ParseNamedType();
    }

    private GroupTypeSyntax ParseGroupType()
    {
        SyntaxToken open = Advance();

        if (IsOperator(")"))
        {
            throw Fail("expected a type between the parentheses", Current, hint: "a function type without parameters is written Function(), as in Function() -> String");
        }

        TypeSyntax inner = ParseType();

        if (IsOperator(","))
        {
            throw Fail("parentheses group a single type", Current, hint: "a function type is written Function(A, B) -> R");
        }

        RejectArrowAfterType(inner);
        RejectReturnArrow();
        ExpectOperator(")", "')' to close the parenthesized type");
        RejectReturnArrow();
        return new() { Inner = inner, IsNullable = ParseNullableMarker(), Span = SpanFrom(open) };
    }

    private FunctionTypeSyntax ParseFunctionType()
    {
        SyntaxToken start = Advance();
        Advance();
        ParserContext saved = Enter(0);
        List<TypeSyntax> parameters = [];

        while (!IsOperator(")"))
        {
            parameters.Add(ParseType());

            if (IsOperator(":"))
            {
                throw Fail("a function type lists only the parameter types, not their names", Current, hint: "write Function(Integer), not Function(count: Integer)");
            }

            RejectArrowAfterType(parameters[^1]);

            if (!IsOperator(","))
            {
                break;
            }

            Advance();

            if (IsOperator(")"))
            {
                throw Fail("expected a type after ',' in a function type", Current, hint: "remove the trailing ','");
            }
        }

        ExpectOperator(")", "')' or ',' in the parameter types of 'Function('");
        Leave(saved);

        if (!IsOperator("->"))
        {
            return new() { Parameters = parameters, IsNullable = ParseNullableMarker(), Span = SpanFrom(start) };
        }

        Advance();

        if (!StartsUnionMember(Current))
        {
            throw Fail($"expected a return type after '->' but found {Describe(Current)}", Current, hint: "leave '->' out when the result is not constrained");
        }

        TypeSyntax returnType = ParseType();
        return new() { Parameters = parameters, ReturnType = returnType, Span = SpanFrom(start) };
    }

    private bool ParseNullableMarker()
    {
        if (!IsOperator("?"))
        {
            return false;
        }

        Advance();
        return true;
    }

    private void RejectArrowAfterType(TypeSyntax type)
    {
        if (type is FunctionTypeSyntax { ReturnType: null, IsNullable: false } && IsOperator("=>"))
        {
            throw Fail("expected '->' before the return type of a function type but found '=>'", Current, hint: "write Function(A) -> R");
        }
    }

    private void RejectReturnArrow()
    {
        if (IsOperator("->"))
        {
            throw Fail("'->' is only allowed after 'Function(...)' in a type", Current, hint: "a function type is written Function(A, B) -> R");
        }
    }

    private NamedTypeSyntax ParseNamedType()
    {
        SyntaxToken start = ExpectName("a type name");

        if (start.Text == "_")
        {
            throw Fail("'_' is not a type name", start);
        }

        string name = start.Text;

        while (IsOperator("."))
        {
            Advance();
            SyntaxToken part = Advance();

            if (part.Kind != SyntaxTokenKind.Name)
            {
                throw Fail("expected a name after '.' in a type", part);
            }

            name += "." + part.Text;
        }

        if (name == "Function" && IsOperator("("))
        {
            throw Fail("a function type has no space before '('", Current, hint: "write Function(Item), not Function (Item)");
        }

        if (name == "Function")
        {
            RejectReturnArrow();
        }

        if (name == "Function" && IsOperator("<"))
        {
            throw Fail("'Function' takes no type argument", Current, hint: "write the parameter types in parentheses: Function(Item) -> Condition");
        }

        TypeSyntax? argument = null;

        if (IsOperator("<"))
        {
            Advance();
            argument = ParseType();

            if (IsOperator(">="))
            {
                throw Fail("expected '>' to close the type argument but found '>='", Current, hint: "put a space between '>' and '='");
            }

            ExpectOperator(">", "'>' to close the type argument");
        }

        return new() { Span = SpanFrom(start), Name = name, Argument = argument, IsNullable = ParseNullableMarker() };
    }
}
