namespace Markwardt.ControlScript;

/// <summary>
/// The script side of the structural items <c>if</c>, <c>for</c> and <c>match</c> that node trees and tray menus share: which part is shown, how items are told apart and how loop variables follow their item.
/// </summary>
internal interface INodeStructures
{
    /// <summary>
    /// Finds the branch of an <c>if</c> that holds.
    /// </summary>
    /// <param name="node">The <c>if</c>.</param>
    /// <param name="scope">The scope of the conditions.</param>
    /// <returns>The index of the branch, the number of branches for the <c>else</c> block, or -1 for nothing.</returns>
    int ChooseBranch(NodeIfSyntax node, IScriptScope scope);

    /// <summary>
    /// Finds the arm of a <c>match</c> that matches.
    /// </summary>
    /// <param name="node">The <c>match</c>.</param>
    /// <param name="scope">The scope of the subject and guards.</param>
    /// <returns>The index of the arm, or a list of the index and the subject when the arm binds variables.</returns>
    /// <exception cref="ScriptException">No arm matches.</exception>
    ScriptValue ChooseArm(NodeMatchSyntax node, IScriptScope scope);

    /// <summary>
    /// Declares the variables of a destructuring loop pattern, each derived from the item so that it follows the item when that changes.
    /// </summary>
    /// <param name="pattern">The pattern.</param>
    /// <param name="item">The cell of the item.</param>
    /// <param name="scope">The scope of the item.</param>
    void DeclareDestructured(PatternSyntax pattern, IStateCell item, IScriptScope scope);

    /// <summary>
    /// Computes the key that identifies an item of a loop.
    /// </summary>
    /// <param name="key">The <c>key</c> expression, or <see langword="null" />.</param>
    /// <param name="pattern">The loop pattern.</param>
    /// <param name="item">The item.</param>
    /// <param name="scope">The scope of the loop.</param>
    /// <returns>The key, or <see langword="null" /> to match the item by position.</returns>
    ScriptValue? KeyOf(ExpressionSyntax? key, PatternSyntax pattern, ScriptValue item, IScriptScope scope);

    /// <summary>
    /// Gets the key an item has of its own.
    /// </summary>
    /// <param name="item">The item.</param>
    /// <returns>The key, or <see langword="null" /> when it has none.</returns>
    ScriptValue? DefaultKey(ScriptValue item);
}

/// <inheritdoc />
internal sealed class NodeStructures(IReactiveGraph graph, IEvaluator evaluator, IValueOperations operations) : INodeStructures
{
    /// <inheritdoc />
    public int ChooseBranch(NodeIfSyntax node, IScriptScope scope)
    {
        for (int index = 0; index < node.Branches.Count; index++)
        {
            if (operations.IsTrue(evaluator.EvaluateSynchronously(node.Branches[index].Condition, scope, null, "if")))
            {
                return index;
            }
        }

        return node.ElseBlock is null ? -1 : node.Branches.Count;
    }

    /// <inheritdoc />
    public ScriptValue ChooseArm(NodeMatchSyntax node, IScriptScope scope)
    {
        ScriptValue subject = evaluator.EvaluateSynchronously(node.Subject, scope, null, "match");
        for (int index = 0; index < node.Arms.Count; index++)
        {
            NodeMatchArmSyntax arm = node.Arms[index];
            ScriptScope scratch = new(scope);
            if (!Matches(arm.Pattern, subject, scratch))
            {
                continue;
            }

            if (arm.Guard is not null && !operations.IsTrue(evaluator.EvaluateSynchronously(arm.Guard, scratch, null, "match guard")))
            {
                continue;
            }

            return scratch.Variables.Count == 0 ? new IntegerValue(index) : ListValue.Of([new IntegerValue(index), subject]);
        }

        throw ScriptException.MatchError($"No arm of the match matches {subject.Describe()}");
    }

    /// <inheritdoc />
    public void DeclareDestructured(PatternSyntax pattern, IStateCell item, IScriptScope scope)
    {
        foreach (string name in Names(pattern))
        {
            IDerivedCell cell = graph.CreateDerived(name, () =>
            {
                ScriptValue current = item.Value;
                ScriptScope scratch = new(scope);
                return Matches(pattern, current, scratch) && scratch.FindLocal(name) is { } bound
                    ? bound.Read()
                    : throw ScriptException.MatchError($"The loop pattern does not match {current.Describe()}");
            });
            Variable variable = new(name, VariableKind.Derive);
            variable.Attach(cell);
            scope.Add(variable);
        }
    }

    /// <inheritdoc />
    public ScriptValue? KeyOf(ExpressionSyntax? key, PatternSyntax pattern, ScriptValue item, IScriptScope scope)
    {
        if (key is null)
        {
            return DefaultKey(item);
        }

        IScriptScope scratch = scope.CreateChild();
        if (pattern is BindingPatternSyntax binding)
        {
            scratch.Declare(binding.Name, item);
        }
        else
        {
            Matches(pattern, item, scratch);
        }

        return evaluator.EvaluateSynchronously(key, scratch, null, "key");
    }

    /// <inheritdoc />
    public ScriptValue? DefaultKey(ScriptValue item)
        => item switch
        {
            RecordValue record when record.Type.KeyField is RecordField field => record.Get(field.Name),
            EnumerationMember or TextValue or IntegerValue or NumberValue => item,
            _ => null,
        };

    private bool Matches(PatternSyntax pattern, ScriptValue value, IScriptScope target)
    {
        ValueTask<bool> task = evaluator.Bind(pattern, value, target);
        return task.IsCompleted ? task.GetAwaiter().GetResult() : throw ScriptException.ValueError("Building a node cannot suspend");
    }

    private IEnumerable<string> Names(PatternSyntax pattern)
        => pattern switch
        {
            BindingPatternSyntax binding => [binding.Name],
            RestPatternSyntax rest => [rest.Name],
            ListPatternSyntax list => list.Items.SelectMany(Names).Distinct(),
            MapPatternSyntax map => map.Entries.SelectMany(Names).Distinct(),
            RecordPatternSyntax record => record.Entries.SelectMany(Names).Distinct(),
            AlternativesPatternSyntax alternatives => alternatives.Alternatives.SelectMany(Names).Distinct(),
            _ => [],
        };

    private IEnumerable<string> Names(PatternEntrySyntax entry)
        => entry.Pattern is { } nested ? Names(nested) : [entry.Name];
}
