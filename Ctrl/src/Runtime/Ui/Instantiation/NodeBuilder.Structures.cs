namespace Markwardt.ControlScript;

internal sealed partial class NodeBuilder
{
    private void SyncVoid(ValueTask task)
    {
        if (!task.IsCompleted)
        {
            throw ScriptException.ValueError("Building a node cannot suspend");
        }

        task.GetAwaiter().GetResult();
    }

    private ChildSegment BuildBlock(IReadOnlyList<NodeItemSyntax> items, BuildFrame frame, string prefix)
    {
        BuildFrame inner = frame with { Scope = frame.Scope.CreateChild() };
        Sync(Declare(items, inner));
        SegmentGroup group = new();
        SyncVoid(AddChildren(group, items, inner, prefix));
        return group;
    }

    private void CreateStructuralBinding(string name, Func<ScriptValue> compute, Action<ScriptValue> show, BuildFrame frame)
    {
        IBinding binding = graph.CreateBinding(name, compute, show, error => errors.Report(name, error, frame.Window));
        frame.Lifetime.Add(binding);
        try
        {
            show(binding.Value);
        }
        catch (ScriptException exception) when (!exception.Data.Contains(BuildLimits.Marker))
        {
            errors.Report(name, exception, frame.Window);
        }
    }

    private ChildSegment BuildIf(NodeIfSyntax node, BuildFrame frame, string key)
    {
        SwitchSegment segment = new(frame.Window, frame.Lifetime);
        ScriptValue Choose()
        {
            for (int index = 0; index < node.Branches.Count; index++)
            {
                if (operations.IsTrue(Evaluate(node.Branches[index].Condition, frame.Scope, null, "if")))
                {
                    return new IntegerValue(index);
                }
            }

            return new IntegerValue(node.ElseBlock is null ? -1 : node.Branches.Count);
        }

        void Show(ScriptValue value)
        {
            int branch = (int)((IntegerValue)value).Value;
            if (branch == segment.Branch)
            {
                return;
            }

            NodeBlockSyntax? block = branch < 0 ? null : branch < node.Branches.Count ? node.Branches[branch].Block : node.ElseBlock;
            segment.Show(branch, block is null ? null : lifetime => BuildBlock(block.Items, frame with { Lifetime = lifetime }, $"{key}.b{branch}."));
        }

        CreateStructuralBinding("if", Choose, Show, frame);
        return segment;
    }

    private ChildSegment BuildMatch(NodeMatchSyntax node, BuildFrame frame, string key)
    {
        SwitchSegment segment = new(frame.Window, frame.Lifetime);
        ScriptValue Choose()
        {
            ScriptValue subject = Evaluate(node.Subject, frame.Scope, null, "match");
            for (int index = 0; index < node.Arms.Count; index++)
            {
                NodeMatchArmSyntax arm = node.Arms[index];
                ScriptScope scratch = new(frame.Scope);
                if (!Sync(evaluator.Bind(arm.Pattern, subject, scratch)))
                {
                    continue;
                }

                if (arm.Guard is not null && !operations.IsTrue(Evaluate(arm.Guard, scratch, null, "match guard")))
                {
                    continue;
                }

                return scratch.Variables.Count == 0 ? new IntegerValue(index) : ListValue.Of([new IntegerValue(index), subject]);
            }

            throw ScriptException.MatchError($"No arm of the match matches {subject.Describe()}");
        }

        void Show(ScriptValue value)
        {
            int index = (int)(value is ListValue pair ? ((IntegerValue)pair[0]).Value : ((IntegerValue)value).Value);
            bool binds = value is ListValue;
            if (index == segment.Branch && !binds)
            {
                return;
            }

            NodeMatchArmSyntax arm = node.Arms[index];
            segment.Show(index, lifetime =>
            {
                BuildFrame armFrame = frame with { Lifetime = lifetime, Scope = frame.Scope.CreateChild() };
                if (binds)
                {
                    Sync(evaluator.Bind(arm.Pattern, ((ListValue)value)[1], armFrame.Scope));
                }

                return BuildBlock(arm.Block.Items, armFrame, $"{key}.m{index}.");
            });
        }

        CreateStructuralBinding("match", Choose, Show, frame);
        return segment;
    }

    private ChildSegment BuildFor(NodeForSyntax node, BuildFrame frame, string key)
    {
        string? itemName = (node.Pattern as BindingPatternSyntax)?.Name;
        string variable = itemName ?? "\u0002item";
        RepeatSegment segment = new(
            graph,
            frame.Window,
            frame.Lifetime,
            frame.Scope,
            variable,
            null,
            entry => KeyOf(node.Key, entry, frame, node.Pattern, variable),
            item =>
            {
                BuildFrame itemFrame = frame with { Scope = item.Scope, Lifetime = item.Lifetime, Repeated = true, RepeatKey = item.KeyValue };
                if (itemName is null)
                {
                    Sync(evaluator.Bind(node.Pattern, item.ItemCell.Value, item.Scope));
                }

                return BuildBlock(node.Block.Items, itemFrame, $"{key}.{item.Key}.");
            });
        CreateStructuralBinding("for", () => Evaluate(node.Iterable, frame.Scope, null, "for"), value => segment.Reconcile(Entries(value)), frame);
        return segment;
    }

    private IReadOnlyList<RepeatEntry> Entries(ScriptValue value)
        => [.. operations.Iterate(value).Select((item, index) => new RepeatEntry(item, index))];

    private ScriptValue? KeyOf(ExpressionSyntax? key, RepeatEntry entry, BuildFrame frame, PatternSyntax? pattern, string variable)
    {
        if (key is null)
        {
            return DefaultKey(entry.Item);
        }

        IScriptScope scratch = frame.Scope.CreateChild();
        scratch.Declare(variable, entry.Item);
        if (pattern is not null and not BindingPatternSyntax)
        {
            Sync(evaluator.Bind(pattern, entry.Item, scratch));
        }

        return Evaluate(key, scratch, null, "key");
    }

    private ScriptValue? DefaultKey(ScriptValue item)
        => item switch
        {
            RecordValue record when record.Type.KeyField is RecordField field => record.Get(field.Name),
            EnumerationMember or StringValue or IntegerValue or FloatValue => item,
            _ => null,
        };
}
