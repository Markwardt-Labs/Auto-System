namespace Markwardt.ControlScript;

internal sealed partial class ModuleChecker
{
    /// <summary>
    /// Checks a match statement: the subject, every arm's bindings, patterns, guard and body, and whether the arms cover every value.
    /// </summary>
    /// <param name="match">The statement.</param>
    /// <param name="tail">The type the match is expected to produce when it ends a block, if known.</param>
    private void VisitMatch(MatchStatementSyntax match, StaticType? tail = null)
    {
        ExprResult subject = Visit(match.Subject);
        foreach (MatchArmSyntax arm in match.Arms)
        {
            Push();
            BindArm(arm.Pattern, subject);
            if (arm.Guard is not null)
            {
                Condition(arm.Guard);
            }

            VisitBlock(arm.Body.Statements, StatementContext.Other, tail);
            Pop();
        }

        CheckExhaustive(match.Span, subject.Type, match.Arms.Select(arm => (arm.Pattern, arm.Guard is not null)));
    }

    /// <summary>
    /// Declares the names bound by an arm pattern and checks the pattern's parts.
    /// </summary>
    /// <param name="pattern">The arm pattern.</param>
    /// <param name="subject">The matched value.</param>
    private void BindArm(PatternSyntax pattern, ExprResult subject)
    {
        foreach (Symbol symbol in BindPattern(pattern, false, subject.Type, SymbolKind.Binding))
        {
            symbol.IsTainted |= subject.Tainted;
            CheckCasing(symbol, camel: true, "a pattern binding");
        }

        VisitPatternParts(pattern, subject.Type);
    }

    /// <summary>
    /// Reports a match without a catch-all arm unless the arms provably cover a Condition or every member of an enumeration.
    /// </summary>
    /// <param name="span">The span of the match.</param>
    /// <param name="subject">The type of the subject.</param>
    /// <param name="arms">The arm patterns with whether each has a guard.</param>
    private void CheckExhaustive(SourceSpan span, StaticType subject, IEnumerable<(PatternSyntax Pattern, bool Guarded)> arms)
    {
        List<PatternSyntax> unguarded = [.. arms.Where(arm => !arm.Guarded).SelectMany(arm => Flatten(arm.Pattern))];
        if (unguarded.Any(pattern => pattern is WildcardPatternSyntax or BindingPatternSyntax))
        {
            return;
        }

        bool hasTrue = unguarded.Any(pattern => pattern is LiteralPatternSyntax { Value: BooleanLiteralSyntax { Value: true } });
        bool hasFalse = unguarded.Any(pattern => pattern is LiteralPatternSyntax { Value: BooleanLiteralSyntax { Value: false } });
        if (hasTrue && hasFalse)
        {
            return;
        }

        List<string[]> paths = [.. unguarded.OfType<MemberPatternSyntax>().Select(pattern => pattern.Path.Split('.'))];
        StaticType? enumeration = subject.Kind == StaticTypeKind.Enumeration ? subject : paths.Count > 0 && paths.All(path => path.Length == 2 && path[0] == paths[0][0]) ? StaticType.EnumerationOf(paths[0][0]) : null;
        if (enumeration is not null)
        {
            IReadOnlyList<string> members = EnumerationMemberNames(enumeration);
            if (members.Count > 0 && members.All(member => paths.Any(path => path[^1] == member)))
            {
                return;
            }
        }

        Warning(codes.NonExhaustiveMatch, "this match has no catch-all arm, so a value that no arm accepts throws MatchError", TextSpan(span.Start.Offset, 5), "end the match with a '_ =>' arm, or list every member of the enumeration");
    }

    /// <summary>
    /// Expands alternatives into their parts.
    /// </summary>
    /// <param name="pattern">The pattern.</param>
    /// <returns>The pattern, or the alternatives of an alternatives pattern.</returns>
    private IEnumerable<PatternSyntax> Flatten(PatternSyntax pattern)
        => pattern is AlternativesPatternSyntax alternatives ? alternatives.Alternatives.SelectMany(Flatten) : [pattern];

    /// <summary>
    /// Resolves the names, types and constants inside a pattern and checks them against the matched type.
    /// </summary>
    /// <param name="pattern">The pattern.</param>
    /// <param name="subject">The static type of the matched value.</param>
    private void VisitPatternParts(PatternSyntax pattern, StaticType subject)
    {
        switch (pattern)
        {
            case LiteralPatternSyntax { Value: not NullLiteralSyntax } literal:
                ExprResult value = Visit(literal.Value);
                CheckAssignable(subject, value.Type, literal.Value, "the pattern");
                break;
            case MemberPatternSyntax member:
                ExprResult resolved = ResolvePath(member.Path, member.Span.Start.Offset);
                if (subject.Kind == StaticTypeKind.Enumeration && resolved.Type.Kind == StaticTypeKind.Enumeration && subject.Name != resolved.Type.Name)
                {
                    Error(codes.TypeMismatch, $"expected {subject.Describe()}, found {resolved.Type.Describe()} for the pattern", member.Span);
                }

                break;
            case RangePatternSyntax range:
                if (range.Start is not null)
                {
                    Visit(range.Start);
                }

                if (range.End is not null)
                {
                    Visit(range.End);
                }

                break;
            case EqualityPatternSyntax equality:
                Visit(equality.Value, subject);
                break;
            case TypePatternSyntax type:
                TypeFromSyntax(type.Type);
                break;
            case ListPatternSyntax list:
                foreach (PatternSyntax item in list.Items)
                {
                    VisitPatternParts(item, subject.Kind == StaticTypeKind.List ? subject.Element : StaticType.Unknown);
                }

                break;
            case MapPatternSyntax map:
                foreach (PatternEntrySyntax entry in map.Entries.Where(entry => entry.Pattern is not null))
                {
                    VisitPatternParts(entry.Pattern!, subject.Kind == StaticTypeKind.Map ? subject.Element : StaticType.Unknown);
                }

                break;
            case RecordPatternSyntax record:
                VisitRecordPattern(record);
                break;
            case AlternativesPatternSyntax alternatives:
                foreach (PatternSyntax alternative in alternatives.Alternatives)
                {
                    VisitPatternParts(alternative, subject);
                }

                break;
        }
    }

    /// <summary>
    /// Checks the type name and fields of a record pattern.
    /// </summary>
    /// <param name="record">The pattern.</param>
    private void VisitRecordPattern(RecordPatternSyntax record)
    {
        SourceSpan nameSpan = TextSpan(record.Span.Start.Offset, record.TypeName.Length);
        ExprResult type = ResolveName(record.TypeName, nameSpan, ReferenceKind.Read);
        bool isRecord = type.Record is not null || type.Symbol?.Resolved.Kind == SymbolKind.Record;
        if (!isRecord && (type.Symbol is not null || type.Path is null))
        {
            if (type.Symbol is not null)
            {
                Error(codes.TypeMismatch, $"'{record.TypeName}' is not a record, so it cannot be used in a record pattern", nameSpan);
            }

            return;
        }

        foreach (PatternEntrySyntax entry in record.Entries.Where(entry => !entry.IsRest))
        {
            SourceSpan entrySpan = TextSpan(entry.Span.Start.Offset, entry.Name.Length);
            ExprResult field = ResolveRecordMember(StaticType.RecordOf(record.TypeName, type.Symbol?.Resolved), entry.Name, entrySpan, ReferenceKind.Read);
            if (entry.Pattern is not null)
            {
                VisitPatternParts(entry.Pattern, field.Type);
            }
        }
    }

    /// <summary>
    /// Resolves a dotted name such as an enumeration member path.
    /// </summary>
    /// <param name="path">The dotted path.</param>
    /// <param name="offset">The source offset of its first character.</param>
    /// <returns>The result of the last segment.</returns>
    private ExprResult ResolvePath(string path, int offset)
    {
        string[] parts = path.Split('.');
        ExprResult result = ResolveName(parts[0], TextSpan(offset, parts[0].Length), ReferenceKind.Read);
        int position = offset + parts[0].Length + 1;
        for (int index = 1; index < parts.Length; index++)
        {
            result = ResolveMember(result, parts[index], TextSpan(position, parts[index].Length), false);
            position += parts[index].Length + 1;
        }

        return result;
    }
}
