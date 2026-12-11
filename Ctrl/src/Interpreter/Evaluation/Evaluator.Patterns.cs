namespace Markwardt.ControlScript;

internal sealed partial class Evaluator
{
    /// <inheritdoc />
    public async ValueTask<bool> Bind(PatternSyntax pattern, ScriptValue value, IScriptScope scope, VariableKind kind = VariableKind.Let, CancellationToken cancellation = default)
    {
        ExecutionFrame? previous = callStack.Current;
        ExecutionFrame frame = Enter("<pattern>", cancellation: cancellation);
        try
        {
            List<KeyValuePair<string, ScriptValue>> bindings = [];
            if (!await MatchPattern(pattern, value, bindings, scope, frame, true))
            {
                return false;
            }

            foreach (KeyValuePair<string, ScriptValue> binding in bindings)
            {
                DeclareName(scope, binding.Key, kind, null, binding.Value);
            }

            return true;
        }
        catch (ScriptException exception) when (Trace(exception, frame))
        {
            throw exception.Relayed();
        }
        finally
        {
            callStack.Current = previous;
        }
    }

    private async ValueTask<bool> MatchPattern(PatternSyntax pattern, ScriptValue value, List<KeyValuePair<string, ScriptValue>> bindings, IScriptScope scope, ExecutionFrame frame, bool destructure)
    {
        switch (pattern)
        {
            case WildcardPatternSyntax:
                return true;
            case BindingPatternSyntax binding:
                bindings.Add(new(binding.Name, value));
                return true;
            case LiteralPatternSyntax literal:
                return operations.Equal(value, await Eval(literal.Value, scope, frame));
            case EqualityPatternSyntax equality:
                return operations.Equal(value, await Eval(equality.Value, scope, frame));
            case TypePatternSyntax type:
                return operations.IsType(value, ResolveType(type.Type, scope));
            case RangePatternSyntax range:
                return await MatchRange(range, value, scope, frame);
            case MemberPatternSyntax member:
                return operations.Equal(value, ResolveMemberPath(member.Path, value, scope));
            case AlternativesPatternSyntax alternatives:
                foreach (PatternSyntax alternative in alternatives.Alternatives)
                {
                    int mark = bindings.Count;
                    if (await MatchPattern(alternative, value, bindings, scope, frame, destructure))
                    {
                        return true;
                    }

                    bindings.RemoveRange(mark, bindings.Count - mark);
                }

                return false;
            case ListPatternSyntax list:
                return await MatchList(list, value, bindings, scope, frame, destructure);
            case MapPatternSyntax map:
                return await MatchMap(map, value, bindings, scope, frame, destructure);
            case RecordPatternSyntax record:
                return await MatchRecord(record, value, bindings, scope, frame, destructure);
            default:
                throw ScriptException.UnsupportedError($"The pattern {pattern.GetType().Name} is not supported here");
        }
    }

    private async ValueTask<bool> MatchRange(RangePatternSyntax range, ScriptValue value, IScriptScope scope, ExecutionFrame frame)
    {
        bool floatBound = range.Start is FloatLiteralSyntax || range.End is FloatLiteralSyntax;
        if (value is not (IntegerValue or NumberValue) || (value is NumberValue && !floatBound))
        {
            return false;
        }

        if (range.Start is not null && operations.Compare(value, await Eval(range.Start, scope, frame)) is not >= 0)
        {
            return false;
        }

        if (range.End is null)
        {
            return true;
        }

        int? order = operations.Compare(value, await Eval(range.End, scope, frame));
        return range.IsInclusive ? order is <= 0 : order is < 0;
    }

    private ScriptValue ResolveMemberPath(string path, ScriptValue subject, IScriptScope scope)
    {
        string[] segments = path.Split('.');
        if (segments[0].Length == 0)
        {
            return subject is EnumerationMember member && segments.Length == 2 ? member.Type.Member(segments[1]) : throw ScriptException.ValueError($"The member pattern '{path}' needs an enumeration member as the subject");
        }

        ScriptValue current = (scope.Find(segments[0]) ?? throw UnknownName(segments[0], scope)).Read();
        for (int index = 1; index < segments.Length; index++)
        {
            current = operations.GetMember(current, segments[index]);
        }

        return current;
    }

    private async ValueTask<bool> MatchList(ListPatternSyntax pattern, ScriptValue value, List<KeyValuePair<string, ScriptValue>> bindings, IScriptScope scope, ExecutionFrame frame, bool destructure)
    {
        if (value is not ListValue source)
        {
            return destructure ? throw ScriptException.TypeError($"Cannot destructure {value.TypeName} as a list") : false;
        }

        List<ScriptValue> items = [.. source.Items];
        int restIndex = pattern.Items.ToList().FindIndex(item => item is RestPatternSyntax);
        if (restIndex < 0)
        {
            if (!destructure && items.Count != pattern.Items.Count)
            {
                return false;
            }

            for (int index = 0; index < pattern.Items.Count; index++)
            {
                if (!await MatchPattern(pattern.Items[index], index < items.Count ? items[index] : NullValue.Instance, bindings, scope, frame, destructure))
                {
                    return false;
                }
            }

            return true;
        }

        int before = restIndex;
        int after = pattern.Items.Count - restIndex - 1;
        if (!destructure && items.Count < before + after)
        {
            return false;
        }

        for (int index = 0; index < before; index++)
        {
            if (!await MatchPattern(pattern.Items[index], index < items.Count ? items[index] : NullValue.Instance, bindings, scope, frame, destructure))
            {
                return false;
            }
        }

        int tailStart = Math.Max(before, items.Count - after);
        for (int offset = 0; offset < after; offset++)
        {
            int position = tailStart + offset;
            if (!await MatchPattern(pattern.Items[restIndex + 1 + offset], position < items.Count ? items[position] : NullValue.Instance, bindings, scope, frame, destructure))
            {
                return false;
            }
        }

        bindings.Add(new(((RestPatternSyntax)pattern.Items[restIndex]).Name, ListValue.Of(items.Skip(before).Take(Math.Max(0, tailStart - before)))));
        return true;
    }

    private async ValueTask<bool> MatchMap(MapPatternSyntax pattern, ScriptValue value, List<KeyValuePair<string, ScriptValue>> bindings, IScriptScope scope, ExecutionFrame frame, bool destructure)
    {
        MapValue? map = value as MapValue ?? (destructure && value is RecordValue record ? record.ToMap() : null);
        if (map is null)
        {
            return destructure ? throw ScriptException.TypeError($"Cannot destructure {value.TypeName} as a map") : false;
        }

        HashSet<string> used = [];
        foreach (PatternEntrySyntax entry in pattern.Entries.Where(entry => !entry.IsRest))
        {
            used.Add(entry.Name);
            if (!map.Entries.TryGetValue(entry.Name, out ScriptValue? entryValue))
            {
                if (!destructure)
                {
                    return false;
                }

                entryValue = NullValue.Instance;
            }

            if (entry.Pattern is null)
            {
                bindings.Add(new(entry.Name, entryValue));
            }
            else if (!await MatchPattern(entry.Pattern, entryValue, bindings, scope, frame, destructure))
            {
                return false;
            }
        }

        foreach (PatternEntrySyntax rest in pattern.Entries.Where(entry => entry.IsRest))
        {
            bindings.Add(new(rest.Name, MapValue.Of(map.Entries.Where(pair => !used.Contains(pair.Key)))));
        }

        return true;
    }

    private async ValueTask<bool> MatchRecord(RecordPatternSyntax pattern, ScriptValue value, List<KeyValuePair<string, ScriptValue>> bindings, IScriptScope scope, ExecutionFrame frame, bool destructure)
    {
        ScriptValue? declared = scope.Find(pattern.TypeName) is { IsInitialized: true } variable ? variable.Read() : null;
        RecordType type = declared as RecordType ?? registry.FindRecord(pattern.TypeName) ?? throw ScriptException.ReferenceError($"Unknown record '{pattern.TypeName}' in a pattern.{scope.VisibleNames.DidYouMean(pattern.TypeName)}");
        if (value is not RecordValue instance || !ReferenceEquals(instance.Type, type))
        {
            return destructure ? throw ScriptException.TypeError($"Cannot destructure {value.TypeName} as {type.Name}") : false;
        }

        HashSet<string> used = [];
        foreach (PatternEntrySyntax entry in pattern.Entries.Where(entry => !entry.IsRest))
        {
            used.Add(entry.Name);
            int index = type.RequireIndex(entry.Name);
            if (entry.Pattern is not null && !await MatchPattern(entry.Pattern, instance.GetAt(index), bindings, scope, frame, destructure))
            {
                return false;
            }
        }

        foreach (PatternEntrySyntax rest in pattern.Entries.Where(entry => entry.IsRest))
        {
            bindings.Add(new(rest.Name, MapValue.Of(instance.ToMap().Entries.Where(pair => !used.Contains(pair.Key)))));
        }

        return true;
    }
}
