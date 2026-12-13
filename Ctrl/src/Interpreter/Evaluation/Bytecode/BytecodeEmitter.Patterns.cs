namespace Markwardt.ControlScript;

internal sealed partial class BytecodeEmitter
{
    /// <summary>
    /// Compiles a <c>match</c>: each arm tests its pattern and guard in turn, and the first that matches runs its body.
    /// </summary>
    /// <param name="match">The statement.</param>
    /// <param name="target">The register for the value of the statement, or -1 when it is not used.</param>
    /// <param name="expected">Where the type the value is expected to have comes from, or <see langword="null" />.</param>
    private void Match(MatchStatementSyntax match, int target, Expectation? expected)
    {
        List<List<string>> arms = [];
        foreach (MatchArmSyntax arm in match.Arms)
        {
            if (!CanCompile(arm.Pattern, out List<string> names))
            {
                Execute(match, target, expected);
                return;
            }

            arms.Add(names);
        }

        int mark = registers;
        int subject = Allocate();
        Into(match.Subject, subject);
        List<int> ends = [];
        for (int index = 0; index < match.Arms.Count; index++)
        {
            MatchArmSyntax arm = match.Arms[index];
            int armMark = registers;
            Dictionary<string, int> bindings = Reserve(arms[index]);
            List<int> fails = [];
            Pattern(arm.Pattern, subject, false, bindings, fails);
            bool scoped = arms[index].Any(IsCaptured);
            EnterBlock(scoped);
            DeclareAll(bindings);
            int guardFail = arm.Guard is null ? -1 : Condition(arm.Guard);
            span = arm.Span;
            Body(arm.Body, target, expected);
            LeaveBlock();
            ends.Add(Write(OpCode.Jump));
            if (guardFail >= 0)
            {
                Aim(guardFail, Next);
                if (scoped)
                {
                    Write(OpCode.LeaveScope, 1);
                }
            }

            foreach (int fail in fails)
            {
                Aim(fail, Next);
            }

            registers = armMark;
        }

        span = match.Span;
        Write(OpCode.NoMatch, subject, 0, 0, "match");
        foreach (int end in ends)
        {
            Aim(end, Next);
        }

        registers = mark;
    }

    /// <summary>
    /// Compiles a declaration whose pattern is not a single name, such as <c>let [a, b] = pair</c>.
    /// </summary>
    /// <param name="declaration">The declaration.</param>
    private void Destructure(VariableDeclarationSyntax declaration)
    {
        if (!CanCompile(declaration.Pattern, out List<string> names))
        {
            Interpreted(declaration, names.Distinct(), declaration.IsConstant ? VariableKind.Constant : VariableKind.Let);
            return;
        }

        int value = Allocate();
        Into(declaration.Value, value, declaration.Type is null ? null : TypeExpectation(declaration.Type));

        if (declaration.Type is not null)
        {
            Write(OpCode.CoerceDeclared, value, 0, 0, declaration);
        }

        Dictionary<string, int> bindings = Reserve(names);
        List<int> fails = [];
        Pattern(declaration.Pattern, value, true, bindings, fails);
        int over = Write(OpCode.Jump);
        foreach (int fail in fails)
        {
            Aim(fail, Next);
        }

        Write(OpCode.NoMatch, value, 0, 0, "declaration");
        Aim(over, Next);
        foreach (KeyValuePair<string, int> binding in bindings)
        {
            if (blocks[^1].Locals.ContainsKey(binding.Key))
            {
                Write(OpCode.NoMatch, value, 0, 0, "declared:" + binding.Key);
                break;
            }

            Declare(binding.Key, binding.Value, declaration.IsConstant ? VariableKind.Constant : VariableKind.Let, null);
        }
    }

    /// <summary>
    /// Compiles the binding of the item of a <c>for</c> loop to its pattern, and returns the names it declares.
    /// </summary>
    /// <param name="pattern">The pattern.</param>
    /// <param name="item">The register of the item.</param>
    /// <returns>The names, or <see langword="null" /> when the pattern is left to the interpreter.</returns>
    private Dictionary<string, int>? ForPattern(PatternSyntax pattern, int item)
    {
        if (!CanCompile(pattern, out List<string> names))
        {
            return null;
        }

        Dictionary<string, int> bindings = Reserve(names);
        List<int> fails = [];
        Pattern(pattern, item, true, bindings, fails);
        int over = Write(OpCode.Jump);
        foreach (int fail in fails)
        {
            Aim(fail, Next);
        }

        Write(OpCode.NoMatch, item, 0, 0, "for");
        Aim(over, Next);
        return bindings;
    }

    private void DeclareAll(Dictionary<string, int> bindings)
    {
        foreach (KeyValuePair<string, int> binding in bindings)
        {
            Declare(binding.Key, binding.Value, VariableKind.Let, null);
        }
    }

    private Dictionary<string, int> Reserve(List<string> names)
    {
        Dictionary<string, int> bindings = new(StringComparer.Ordinal);
        foreach (string name in names)
        {
            bindings[name] = Allocate();
        }

        return bindings;
    }

    private bool CanCompile(PatternSyntax pattern, out List<string> names)
    {
        names = [];
        bool supported = Plan(pattern, names);
        return supported && names.Distinct().Count() == names.Count;
    }

    // Duplicate names and alternatives that bind different names are errors the interpreter words, so it keeps them.
    private bool Plan(PatternSyntax pattern, List<string> names)
    {
        bool supported = true;
        switch (pattern)
        {
            case BindingPatternSyntax binding:
                names.Add(binding.Name);
                break;
            case ListPatternSyntax list:
                foreach (PatternSyntax item in list.Items)
                {
                    if (item is RestPatternSyntax rest)
                    {
                        names.Add(rest.Name);
                    }
                    else
                    {
                        supported &= Plan(item, names);
                    }
                }

                break;
            case MapPatternSyntax map:
                foreach (PatternEntrySyntax entry in map.Entries)
                {
                    if (entry.IsRest || entry.Pattern is null)
                    {
                        names.Add(entry.Name);
                    }
                    else
                    {
                        supported &= Plan(entry.Pattern, names);
                    }
                }

                break;
            case RecordPatternSyntax record:
                foreach (PatternEntrySyntax entry in record.Entries)
                {
                    if (entry.IsRest)
                    {
                        names.Add(entry.Name);
                    }
                    else if (entry.Pattern is not null)
                    {
                        supported &= Plan(entry.Pattern, names);
                    }
                }

                break;
            case AlternativesPatternSyntax alternatives:
                List<string>? first = null;
                foreach (PatternSyntax alternative in alternatives.Alternatives)
                {
                    List<string> own = [];
                    supported &= Plan(alternative, own);
                    own.Sort(StringComparer.Ordinal);
                    if (first is null)
                    {
                        first = own;
                    }
                    else if (!first.SequenceEqual(own))
                    {
                        supported = false;
                    }
                }

                names.AddRange(first ?? []);
                break;
            case RestPatternSyntax:
                supported = false;
                break;
        }

        return supported;
    }

    private void Pattern(PatternSyntax pattern, int value, bool destructure, Dictionary<string, int> bindings, List<int> fails)
    {
        int mark = registers;
        switch (pattern)
        {
            case BindingPatternSyntax binding:
                Write(OpCode.Move, bindings[binding.Name], value);
                break;
            case LiteralPatternSyntax literal:
                Same(literal.Value, value, fails);
                break;
            case EqualityPatternSyntax equality:
                Same(equality.Value, value, fails);
                break;
            case TypePatternSyntax type:
                int test = Allocate();
                Write(OpCode.IsType, test, value, 0, type.Type);
                fails.Add(Write(OpCode.JumpIfFalse, 0, test));
                break;
            case RangePatternSyntax range:
                InRange(range, value, fails);
                break;
            case MemberPatternSyntax member:
                Member(member, value, fails);
                break;
            case AlternativesPatternSyntax alternatives:
                List<int> matched = [];
                for (int index = 0; index < alternatives.Alternatives.Count - 1; index++)
                {
                    List<int> own = [];
                    Pattern(alternatives.Alternatives[index], value, destructure, bindings, own);
                    matched.Add(Write(OpCode.Jump));
                    foreach (int fail in own)
                    {
                        Aim(fail, Next);
                    }
                }

                Pattern(alternatives.Alternatives[^1], value, destructure, bindings, fails);
                foreach (int jump in matched)
                {
                    Aim(jump, Next);
                }

                break;
            case ListPatternSyntax list:
                Items(list, value, destructure, bindings, fails);
                break;
            case MapPatternSyntax map:
                Entries(map, value, destructure, bindings, fails);
                break;
            case RecordPatternSyntax record:
                Fields(record, value, destructure, bindings, fails);
                break;
        }

        registers = mark;
    }

    private void Same(ExpressionSyntax expected, int value, List<int> fails)
    {
        int other = Allocate();
        Into(expected, other);
        int test = Allocate();
        Write(OpCode.Equal, test, value, other);
        fails.Add(Write(OpCode.JumpIfFalse, 0, test));
    }

    private void InRange(RangePatternSyntax range, int value, List<int> fails)
    {
        Require(new PatternStep { Kind = PatternStepKind.Numeric, Count = range.Start is FloatLiteralSyntax || range.End is FloatLiteralSyntax ? 1 : 0 }, value, fails);
        if (range.Start is not null)
        {
            Compare(OpCode.GreaterOrEqual, range.Start, value, fails);
        }

        if (range.End is not null)
        {
            Compare(range.IsInclusive ? OpCode.LessOrEqual : OpCode.Less, range.End, value, fails);
        }
    }

    private void Compare(OpCode comparison, LiteralSyntax bound, int value, List<int> fails)
    {
        int limit = Allocate();
        Into(bound, limit);
        int test = Allocate();
        Write(comparison, test, value, limit);
        fails.Add(Write(OpCode.JumpIfFalse, 0, test));
    }

    private void Member(MemberPatternSyntax member, int value, List<int> fails)
    {
        string[] segments = member.Path.Split('.');
        if (segments[0].Length == 0)
        {
            Require(new PatternStep { Kind = PatternStepKind.ShorthandMember, Name = member.Path }, value, fails);
            return;
        }

        int current = Allocate();
        Load(segments[0], current, false);
        for (int index = 1; index < segments.Length; index++)
        {
            Write(OpCode.GetMember, current, current, 0, new MemberSite(segments[index]));
        }

        int test = Allocate();
        Write(OpCode.Equal, test, value, current);
        fails.Add(Write(OpCode.JumpIfFalse, 0, test));
    }

    private void Items(ListPatternSyntax list, int value, bool destructure, Dictionary<string, int> bindings, List<int> fails)
    {
        Require(new PatternStep { Kind = PatternStepKind.IsList, IsDestructuring = destructure }, value, fails);
        int restIndex = -1;
        for (int index = 0; index < list.Items.Count; index++)
        {
            if (list.Items[index] is RestPatternSyntax)
            {
                restIndex = index;
                break;
            }
        }

        int before = restIndex < 0 ? list.Items.Count : restIndex;
        int after = restIndex < 0 ? 0 : list.Items.Count - restIndex - 1;
        if (!destructure)
        {
            Require(new PatternStep { Kind = restIndex < 0 ? PatternStepKind.CountIs : PatternStepKind.CountAtLeast, Count = before + after }, value, fails);
        }

        for (int index = 0; index < before; index++)
        {
            int item = Allocate();
            Write(OpCode.Pattern, item, value, 0, new PatternStep { Kind = PatternStepKind.Element, Count = index });
            Pattern(list.Items[index], item, destructure, bindings, fails);
        }

        if (restIndex < 0)
        {
            return;
        }

        for (int offset = 0; offset < after; offset++)
        {
            int item = Allocate();
            Write(OpCode.Pattern, item, value, 0, new PatternStep { Kind = PatternStepKind.Tail, Before = before, After = after, Offset = offset });
            Pattern(list.Items[restIndex + 1 + offset], item, destructure, bindings, fails);
        }

        Write(OpCode.Pattern, bindings[((RestPatternSyntax)list.Items[restIndex]).Name], value, 0, new PatternStep { Kind = PatternStepKind.ListRest, Before = before, After = after });
    }

    private void Entries(MapPatternSyntax map, int value, bool destructure, Dictionary<string, int> bindings, List<int> fails)
    {
        int entries = Allocate();
        Write(OpCode.Pattern, entries, value, 0, new PatternStep { Kind = PatternStepKind.AsMap, IsDestructuring = destructure });
        if (!destructure)
        {
            fails.Add(Write(OpCode.JumpIfNull, 0, entries));
        }

        HashSet<string> used = [];
        foreach (PatternEntrySyntax entry in map.Entries.Where(entry => !entry.IsRest))
        {
            used.Add(entry.Name);
            if (!destructure)
            {
                Require(new PatternStep { Kind = PatternStepKind.HasEntry, Name = entry.Name }, entries, fails);
            }

            int item = entry.Pattern is null ? bindings[entry.Name] : Allocate();
            Write(OpCode.Pattern, item, entries, 0, new PatternStep { Kind = PatternStepKind.Entry, Name = entry.Name });
            if (entry.Pattern is not null)
            {
                Pattern(entry.Pattern, item, destructure, bindings, fails);
            }
        }

        foreach (PatternEntrySyntax rest in map.Entries.Where(entry => entry.IsRest))
        {
            Write(OpCode.Pattern, bindings[rest.Name], entries, 0, new PatternStep { Kind = PatternStepKind.MapRest, Names = used });
        }
    }

    private void Fields(RecordPatternSyntax record, int value, bool destructure, Dictionary<string, int> bindings, List<int> fails)
    {
        int instance = Allocate();
        Write(OpCode.Pattern, instance, value, 0, new PatternStep { Kind = PatternStepKind.AsRecord, IsDestructuring = destructure, Name = record.TypeName });
        if (!destructure)
        {
            fails.Add(Write(OpCode.JumpIfNull, 0, instance));
        }

        HashSet<string> used = [];
        foreach (PatternEntrySyntax entry in record.Entries.Where(entry => !entry.IsRest))
        {
            used.Add(entry.Name);
            int field = Allocate();
            Write(OpCode.Pattern, field, instance, 0, new PatternStep { Kind = PatternStepKind.Field, Name = entry.Name });
            if (entry.Pattern is not null)
            {
                Pattern(entry.Pattern, field, destructure, bindings, fails);
            }
        }

        foreach (PatternEntrySyntax rest in record.Entries.Where(entry => entry.IsRest))
        {
            Write(OpCode.Pattern, bindings[rest.Name], instance, 0, new PatternStep { Kind = PatternStepKind.RecordRest, Names = used });
        }
    }

    private void Require(PatternStep step, int subject, List<int> fails)
    {
        int test = Allocate();
        Write(OpCode.Pattern, test, subject, 0, step);
        fails.Add(Write(OpCode.JumpIfFalse, 0, test));
    }
}
