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

        CreateStructuralBinding("if", () => new IntegerValue(structures.ChooseBranch(node, frame.Scope)), Show, frame);
        return segment;
    }

    private ChildSegment BuildMatch(NodeMatchSyntax node, BuildFrame frame, string key)
    {
        SwitchSegment segment = new(frame.Window, frame.Lifetime);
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

        CreateStructuralBinding("match", () => structures.ChooseArm(node, frame.Scope), Show, frame);
        return segment;
    }

    private ChildSegment BuildFor(NodeForSyntax node, BuildFrame frame, string key)
    {
        string? itemName = (node.Pattern as BindingPatternSyntax)?.Name;
        RepeatSegment segment = new(
            graph,
            frame.Window,
            frame.Lifetime,
            frame.Scope,
            itemName,
            null,
            entry => structures.KeyOf(node.Key, node.Pattern, entry.Item, frame.Scope),
            item =>
            {
                BuildFrame itemFrame = frame with { Scope = item.Scope, Lifetime = item.Lifetime, Repeated = true, RepeatKey = item.KeyValue };
                if (itemName is null)
                {
                    structures.DeclareDestructured(node.Pattern, item.ItemCell, item.Scope);
                }

                return BuildBlock(node.Block.Items, itemFrame, $"{key}.{item.Key}.");
            });
        CreateStructuralBinding("for", () => Evaluate(node.Iterable, frame.Scope, null, "for"), value => segment.Reconcile(Entries(value)), frame);
        return segment;
    }

    private IReadOnlyList<RepeatEntry> Entries(ScriptValue value)
        => [.. operations.Iterate(value).Select((item, index) => new RepeatEntry(item, index))];
}
