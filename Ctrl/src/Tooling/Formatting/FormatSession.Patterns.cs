namespace Markwardt.ControlScript;

internal sealed partial class FormatSession
{
    private Doc TypeDoc(TypeSyntax type)
        => type switch
        {
            NamedTypeSyntax named => docs.Text(named.Name + (named.Argument is null ? string.Empty : "<" + printer.PrintFlat(TypeDoc(named.Argument)) + ">") + (named.IsNullable ? "?" : string.Empty)),
            UnionTypeSyntax union => docs.Join(docs.Text(" | "), union.Members.Select(TypeDoc)),
            FunctionTypeSyntax function => docs.Concat(
                docs.Text("Function("),
                docs.Join(docs.Text(", "), function.Parameters.Select(TypeDoc)),
                docs.Text(function.IsNullable ? ")?" : ")"),
                function.ReturnType is null ? docs.Text(string.Empty) : docs.Concat(docs.Text(" -> "), TypeDoc(function.ReturnType))),
            GroupTypeSyntax group => docs.Concat(docs.Text("("), TypeDoc(group.Inner), docs.Text(group.IsNullable ? ")?" : ")")),
            _ => docs.Text(Slice(type)),
        };

    private Doc ParameterDoc(ParameterSyntax parameter)
        => docs.Concat(
            docs.Text((parameter.IsRest ? "..." : string.Empty) + parameter.Name),
            parameter.Type is null ? docs.Text(string.Empty) : docs.Concat(docs.Text(": "), TypeDoc(parameter.Type)),
            parameter.Default is null ? docs.Text(string.Empty) : docs.Concat(docs.Text(" = "), Expr(parameter.Default)));

    private Doc ParametersDoc(IReadOnlyList<ParameterSyntax> parameters, int searchFrom)
    {
        if (parameters.Count == 0)
        {
            return docs.Text("()");
        }

        int open = parsed.FindToken(searchFrom, int.MaxValue, "(")?.Span.Start.Offset ?? searchFrom;
        int close = parsed.End(parameters[^1]);
        SyntaxToken? closing = parsed.FindToken(close, int.MaxValue, ")");
        return Bracketed("(", [.. parameters.Select(ParameterDoc)], ")", SourceBroken(open + 1, closing?.Span.Start.Offset ?? close, parameters));
    }

    private Doc PatternDoc(PatternSyntax pattern)
        => pattern switch
        {
            WildcardPatternSyntax => docs.Text("_"),
            BindingPatternSyntax binding => docs.Text(binding.Name),
            MemberPatternSyntax member => docs.Text(member.Path),
            LiteralPatternSyntax literal => docs.Text(Slice(literal.Value)),
            RangePatternSyntax range => docs.Text((range.Start is null ? string.Empty : Slice(range.Start)) + (range.IsInclusive ? "..=" : "..") + (range.End is null ? string.Empty : Slice(range.End))),
            RestPatternSyntax rest => docs.Text("..." + rest.Name),
            ListPatternSyntax list => docs.Concat(docs.Text("["), docs.Join(docs.Text(", "), list.Items.Select(PatternDoc)), docs.Text("]")),
            MapPatternSyntax map => docs.Concat(docs.Text("Map("), docs.Join(docs.Text(", "), map.Entries.Select(EntryDoc)), docs.Text(")")),
            RecordPatternSyntax record => docs.Concat(docs.Text(record.TypeName + "("), docs.Join(docs.Text(", "), record.Entries.Select(EntryDoc)), docs.Text(")")),
            AlternativesPatternSyntax alternatives => docs.Join(docs.Text(" | "), alternatives.Alternatives.Select(PatternDoc)),
            TypePatternSyntax type => docs.Concat(docs.Text("is "), TypeDoc(type.Type)),
            EqualityPatternSyntax equality => docs.Concat(docs.Text("== "), Expr(equality.Value)),
            _ => docs.Text(Slice(pattern)),
        };

    private Doc EntryDoc(PatternEntrySyntax entry)
        => entry switch
        {
            { IsRest: true } => docs.Text("..." + entry.Name),
            { Pattern: null } => docs.Text(entry.Name),
            _ => docs.Concat(docs.Text(entry.Name + ": "), PatternDoc(entry.Pattern!)),
        };
}
