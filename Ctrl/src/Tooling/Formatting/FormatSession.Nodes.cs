namespace Markwardt.ControlScript;

internal sealed partial class FormatSession
{
    private void EmitNodeItems(IReadOnlyList<NodeItemSyntax> items, int level)
    {
        foreach (NodeItemSyntax item in items)
        {
            EmitNodeItem(item, level);
        }
    }

    private void EmitNodeBlock(NodeBlockSyntax block, int level)
        => EmitNodeItems(block.Items, level);

    private void EmitNodeItem(NodeItemSyntax item, int level)
    {
        int offset = item.Span.Start.Offset;
        switch (item)
        {
            case PropertyItemSyntax property:
                EmitDoc(level, Cat(Text(property.Name + ": "), Expr(property.Value)), offset);
                break;
            case TwoWayBindingSyntax twoWay:
                EmitDoc(level, Cat(Text(twoWay.Name + " <=> "), Expr(twoWay.Target)), offset);
                break;
            case NodeStatementSyntax node:
                EmitStatement(node.Statement, level);
                break;
            case StateBlockSyntax state:
                EmitDoc(level, Text(state.State.ToString()), offset, true);
                EmitNodeItems([.. state.Properties], level + 1);
                break;
            case PartBlockSyntax part:
                EmitDoc(level, Text(part.Name), offset, true);
                EmitNodeItems(part.Items, level + 1);
                break;
            case SlotSyntax slot:
                EmitDoc(level, Text(slot.Name is null ? "slot" : "slot " + slot.Name), offset, slot.Items.Count > 0);
                EmitNodeItems(slot.Items, level + 1);
                break;
            case TemplateSyntax template:
                EmitDoc(level, Cat(Text(template.Kind == TemplateKind.Item ? "item" : "cell"), ParametersDoc(template.Parameters, offset)), offset, true);
                EmitNodeBlock(template.Block, level + 1);
                break;
            case ShortcutSyntax shortcut:
                EmitWithBody(level, Cat(Text("shortcut "), Expr(shortcut.Key), shortcut.Modifiers is null ? Text(string.Empty) : Cat(Text(" with "), Expr(shortcut.Modifiers))), shortcut.Body, offset);
                break;
            case NodeElementSyntax element:
                EmitDoc(level, ElementDoc(element), offset, element.Items.Count > 0);
                EmitNodeItems(element.Items, level + 1);
                break;
            case NodeIfSyntax nodeIf:
                EmitNodeIf(nodeIf, level);
                break;
            case NodeForSyntax nodeFor:
                EmitDoc(level, Cat(Text("for "), PatternDoc(nodeFor.Pattern), Text(" in "), Expr(nodeFor.Iterable), nodeFor.Key is null ? Text(string.Empty) : Cat(Text(" key "), Expr(nodeFor.Key))), offset, true);
                EmitNodeBlock(nodeFor.Block, level + 1);
                break;
            case NodeMatchSyntax nodeMatch:
                EmitNodeMatch(nodeMatch, level);
                break;
            default:
                EmitDoc(level, Text(Slice(item)), offset);
                break;
        }
    }

    private Doc ElementDoc(NodeElementSyntax element)
    {
        List<Doc> parts = [Text(element.Name)];
        switch (element.Form)
        {
            case ArgumentForm.Call:
                int nameEnd = element.Span.Start.Offset + element.Name.Length;
                int open = parsed.FindToken(nameEnd, int.MaxValue, "(")?.Span.Start.Offset ?? nameEnd;
                int close = element.Arguments.Count > 0 ? parsed.End(element.Arguments[^1]) : open + 1;
                int closing = parsed.FindToken(close - (element.Arguments.Count > 0 ? 0 : 1), int.MaxValue, ")")?.Span.Start.Offset ?? close;
                parts.Add(ArgumentsDoc(element.Arguments, open, closing));
                break;
            case ArgumentForm.Literal when element.Arguments.Count == 1:
                parts.Add(Text(" " + Slice(element.Arguments[0].Value)));
                break;
            case ArgumentForm.Path when element.Arguments.Count == 1:
                parts.Add(Text(" "));
                parts.Add(Expr(element.Arguments[0].Value));
                break;
        }

        if (element.DefaultEvent is { } defaultEvent)
        {
            parts.Add(Text(" => "));
            parts.Add(SimpleDoc(defaultEvent) ?? Text(Slice(defaultEvent)));
        }

        return Cat(parts);
    }

    private void EmitNodeIf(NodeIfSyntax nodeIf, int level)
    {
        for (int index = 0; index < nodeIf.Branches.Count; index++)
        {
            NodeBranchSyntax branch = nodeIf.Branches[index];
            Doc header = Cat(Text(index == 0 ? "if " : "else if "), Expr(branch.Condition));
            EmitDoc(level, header, branch.Span.Start.Offset, true, index == 0);
            EmitNodeBlock(branch.Block, level + 1);
        }

        if (nodeIf.ElseBlock is { } elseBlock)
        {
            SyntaxToken? elseToken = elseBlock.Items.Count > 0 ? parsed.PreviousToken(parsed.LogicalLineStart(elseBlock.Items[0].Span.Start.Offset)) : null;
            EmitDoc(level, Text("else"), elseToken?.Span.Start.Offset ?? elseBlock.Span.Start.Offset, true, false);
            EmitNodeBlock(elseBlock, level + 1);
        }
    }

    private void EmitNodeMatch(NodeMatchSyntax nodeMatch, int level)
    {
        EmitDoc(level, Cat(Text("match "), Expr(nodeMatch.Subject)), nodeMatch.Span.Start.Offset, true);
        foreach (NodeMatchArmSyntax arm in nodeMatch.Arms)
        {
            Doc head = Cat(PatternDoc(arm.Pattern), arm.Guard is null ? Text(string.Empty) : Cat(Text(" if "), Expr(arm.Guard)), Text(" =>"));
            if (arm.Block.Items is [NodeElementSyntax { Items.Count: 0, DefaultEvent: null } single])
            {
                EmitDoc(level + 1, Cat(head, Text(" "), ElementDoc(single)), arm.Span.Start.Offset);
            }
            else
            {
                EmitDoc(level + 1, head, arm.Span.Start.Offset, true);
                EmitNodeBlock(arm.Block, level + 2);
            }
        }
    }
}
