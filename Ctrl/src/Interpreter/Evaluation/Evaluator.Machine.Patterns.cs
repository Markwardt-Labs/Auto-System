namespace Markwardt.ControlScript;

internal sealed partial class Evaluator
{
    private ScriptException NoMatch(Machine machine, ScriptValue value, string kind)
    {
        if (kind.StartsWith("declared:", StringComparison.Ordinal))
        {
            ScriptException redeclared = ScriptException.ReferenceError($"'{kind["declared:".Length..]}' is already declared in this scope");
            FillTrace(redeclared.Error, new ExecutionFrame("<pattern>", Materialize(machine)));
            return redeclared;
        }

        return kind switch
        {
            "declaration" => ScriptException.ValueError($"The value {value.Describe()} does not match the pattern of the declaration"),
            "for" => ScriptException.ValueError($"The item {value.Describe()} does not match the pattern of the for loop"),
            _ => ScriptException.MatchError($"No match arm matched {value.Describe()}", value),
        };
    }

    // Destructuring runs in a frame of its own, which shows in the stack trace of an error it raises.
    private Slot MatchStep(Machine machine, Activation activation, Slot subject, PatternStep step)
    {
        if (!step.IsDestructuring)
        {
            return RunStep(activation, subject, step);
        }

        try
        {
            return RunStep(activation, subject, step);
        }
        catch (ScriptException exception)
        {
            FillTrace(exception.Error, new ExecutionFrame("<pattern>", Materialize(machine)));
            throw;
        }
    }

    private Slot RunStep(Activation activation, Slot subject, PatternStep step)
    {
        switch (step.Kind)
        {
            case PatternStepKind.IsList:
                return subject.Reference is ListValue ? Slot.FromCondition(true) : step.IsDestructuring ? throw ScriptException.TypeError($"Cannot destructure {subject.Value!.TypeName} as a list") : Slot.FromCondition(false);
            case PatternStepKind.CountIs:
                return Slot.FromCondition(((ListValue)subject.Reference!).Count == step.Count);
            case PatternStepKind.CountAtLeast:
                return Slot.FromCondition(((ListValue)subject.Reference!).Count >= step.Count);
            case PatternStepKind.Element:
                {
                    ListValue list = (ListValue)subject.Reference!;
                    return step.Count < list.Count ? list.GetSlot(step.Count) : Slot.Null;
                }

            case PatternStepKind.Tail:
                {
                    ListValue list = (ListValue)subject.Reference!;
                    int position = Math.Max(step.Before, list.Count - step.After) + step.Offset;
                    return position < list.Count ? list.GetSlot(position) : Slot.Null;
                }

            case PatternStepKind.ListRest:
                {
                    ListValue list = (ListValue)subject.Reference!;
                    int tailStart = Math.Max(step.Before, list.Count - step.After);
                    ListValue rest = new();
                    for (int index = step.Before; index < tailStart; index++)
                    {
                        rest.Items.AddSlot(list.GetSlot(index));
                    }

                    return Slot.FromReference(rest);
                }

            case PatternStepKind.AsMap:
                {
                    ScriptValue value = subject.Value!;
                    MapValue? map = value as MapValue ?? (step.IsDestructuring && value is RecordValue record ? record.ToMap() : null);
                    return map is not null ? Slot.FromReference(map) : step.IsDestructuring ? throw ScriptException.TypeError($"Cannot destructure {value.TypeName} as a map") : Slot.Null;
                }

            case PatternStepKind.HasEntry:
                return Slot.FromCondition(((MapValue)subject.Reference!).Entries.ContainsKey(step.Name));
            case PatternStepKind.Entry:
                return Slot.From(((MapValue)subject.Reference!).Entries.TryGetValue(step.Name, out ScriptValue? entry) ? entry : NullValue.Instance);
            case PatternStepKind.MapRest:
                return Slot.FromReference(MapValue.Of(((MapValue)subject.Reference!).Entries.Where(pair => !step.Names.Contains(pair.Key))));
            case PatternStepKind.AsRecord:
                {
                    ScriptValue? declared = activation.Scope.Find(step.Name) is { IsInitialized: true } variable ? variable.Read() : null;
                    RecordType type = declared as RecordType ?? registry.FindRecord(step.Name) ?? throw ScriptException.ReferenceError($"Unknown record '{step.Name}' in a pattern.{activation.Scope.VisibleNames.DidYouMean(step.Name)}");
                    ScriptValue value = subject.Value!;
                    if (value is RecordValue instance && ReferenceEquals(instance.Type, type))
                    {
                        return Slot.FromReference(instance);
                    }

                    return step.IsDestructuring ? throw ScriptException.TypeError($"Cannot destructure {value.TypeName} as {type.Name}") : Slot.Null;
                }

            case PatternStepKind.Field:
                {
                    RecordValue instance = (RecordValue)subject.Reference!;
                    return Slot.From(instance.GetAt(instance.Type.RequireIndex(step.Name)));
                }

            case PatternStepKind.RecordRest:
                return Slot.FromReference(MapValue.Of(((RecordValue)subject.Reference!).ToMap().Entries.Where(pair => !step.Names.Contains(pair.Key))));
            case PatternStepKind.Numeric:
                return Slot.FromCondition(subject.IsInteger || (step.Count == 1 && subject.IsNumber));
            default:
                return Slot.FromCondition(operations.Equal(subject.Value!, ResolveMemberPath(step.Name, subject.Value!, activation.Scope)));
        }
    }
}
