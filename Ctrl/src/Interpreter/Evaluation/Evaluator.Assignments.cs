namespace Markwardt.ControlScript;

internal sealed partial class Evaluator
{
    private ScriptValue ApplyCompound(AssignmentOperator op, ScriptValue current, ScriptValue operand)
        => op switch
        {
            AssignmentOperator.AddAssign => operations.Add(current, operand),
            AssignmentOperator.SubtractAssign => operations.Subtract(current, operand),
            AssignmentOperator.MultiplyAssign => operations.Multiply(current, operand),
            AssignmentOperator.DivideAssign => operations.Divide(current, operand),
            AssignmentOperator.RemainderAssign => operations.Remainder(current, operand),
            AssignmentOperator.PowerAssign => operations.Power(current, operand),
            _ => operand,
        };

    private async ValueTask<Flow> ExecAssignment(AssignmentSyntax assignment, IScriptScope scope, ExecutionFrame frame)
    {
        switch (assignment.Target)
        {
            case NameExpressionSyntax name:
                Variable variable = scope.Find(name.Name) ?? throw UnknownName(name.Name, scope);
                ScriptValue? computed = await ComputeAssigned(assignment, variable.Type, scope, frame, () => variable.Read());
                if (computed is not null)
                {
                    variable.Assign(computed);
                }

                break;
            case MemberExpressionSyntax member:
                ScriptValue owner = await Eval(member.Target, scope, frame);
                ScriptType? fieldType = owner is RecordValue record && record.Type.IndexOf(member.Name) is int found and >= 0 ? record.Type.Fields[found].Type : null;
                ScriptValue? memberValue = await ComputeAssigned(assignment, fieldType, scope, frame, () => operations.GetMember(owner, member.Name));
                if (memberValue is not null)
                {
                    operations.SetMember(owner, member.Name, memberValue);
                }

                break;
            case IndexExpressionSyntax index:
                ScriptValue container = await Eval(index.Target, scope, frame);
                ScriptValue key = await Eval(index.Index, scope, frame);
                ScriptValue? itemValue = await ComputeAssigned(assignment, null, scope, frame, () => operations.Index(container, key));
                if (itemValue is not null)
                {
                    operations.SetIndex(container, key, itemValue);
                }

                break;
            default:
                throw ScriptException.TypeError("An assignment target is a variable, a member or an index");
        }

        return Flow.None;
    }

    private async ValueTask<ScriptValue?> ComputeAssigned(AssignmentSyntax assignment, ScriptType? expected, IScriptScope scope, ExecutionFrame frame, Func<ScriptValue> read)
    {
        switch (assignment.Operator)
        {
            case AssignmentOperator.Assign:
                return await Eval(assignment.Value, scope, frame, expected);
            case AssignmentOperator.CoalesceAssign:
                ScriptValue current = read();
                return current is NullValue ? await Eval(assignment.Value, scope, frame, expected) : null;
            default:
                ScriptValue before = read();
                ScriptValue operand = await Eval(assignment.Value, scope, frame);
                frame.Current = assignment.Span;
                return ApplyCompound(assignment.Operator, before, operand);
        }
    }
}
