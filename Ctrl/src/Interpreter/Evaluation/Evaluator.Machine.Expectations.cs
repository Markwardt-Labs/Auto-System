namespace Markwardt.ControlScript;

internal sealed partial class Evaluator
{
    // Worked out only where something needs it, because most code never does.
    private ScriptType? Expected(Expectation? expectation, Machine machine, Activation activation, Span<Slot> r)
    {
        if (expectation is null)
        {
            return null;
        }

        switch (expectation.Kind)
        {
            case ExpectationKind.Type:
                return ResolveType(expectation.Type!, activation.Scope);
            case ExpectationKind.Result:
                return activation.ReturnType ?? (expectation.IncludesCallback ? activation.Function.ExpectedResult : null);
            case ExpectationKind.Element:
                return ExpectedElement(Expected(expectation.Parent, machine, activation, r));
            case ExpectationKind.Like:
                return TypeOfMember(r[expectation.Register].Value!);
            case ExpectationKind.Variable:
                return machine.Cells[activation.Cells + expectation.Register]?.Type;
            case ExpectationKind.Field:
                return r[expectation.Register].Reference is RecordValue record && record.Type.IndexOf(expectation.Name) is int field and >= 0 ? record.Type.Fields[field].Type : null;
            default:
                CallTarget target = expectation.Method >= 0
                    ? r[expectation.Method].Reference is ScriptValue prepared ? ResolveValue(prepared, expectation.Name) : ResolveMethod(r[expectation.Register].Value!, expectation.Name)
                    : ResolveValue(r[expectation.Register].Value!, expectation.Name);
                int position = expectation.Position == -2 ? ((ArgumentBuilder)machine.Iterators[activation.Iterators + expectation.Builder]!).Positional.Count : expectation.Position;
                return target.ExpectedType?.Invoke(position, expectation.Argument);
        }
    }
}
