namespace Markwardt.ControlScript;

internal sealed partial class ModuleChecker
{
    private bool declaringComponent;

    /// <summary>
    /// Finds the placeholders a component declares, in source order.
    /// </summary>
    /// <param name="component">The component.</param>
    /// <returns>The slot items without a block, including those inside blocks that fill the slots of other components.</returns>
    private IReadOnlyList<SlotSyntax> Placeholders(ComponentSyntax component)
        => [.. component.Items.SelectMany(services.Walker.Descendants).OfType<SlotSyntax>().Where(slot => slot.Items.Count == 0)];

    private void CheckDeclaredSlots(ComponentSyntax component)
    {
        Dictionary<string, SlotSyntax> declared = new(StringComparer.Ordinal);
        foreach (SlotSyntax slot in Placeholders(component))
        {
            string name = slot.Name ?? string.Empty;
            if (!declared.TryAdd(name, slot))
            {
                Error(codes.BadSlot, $"the {(slot.Name is null ? "unnamed slot" : $"slot '{slot.Name}'")} is already declared at line {declared[name].Span.Line}", slot.Span, "a component declares each slot once");
            }
            else if (slot.Name is not null)
            {
                CheckCasingOf(slot.Name, SlotNameSpan(slot), true, "a slot");
            }
        }
    }

    private SourceSpan SlotNameSpan(SlotSyntax slot)
        => slot.Name is null ? TextSpan(slot.Span.Start.Offset, "slot".Length) : NameSpan(slot.Span.Start.Offset + "slot".Length, parsed.LogicalLineEnd(slot.Span.Start.Offset), slot.Name);

    /// <summary>
    /// Visits a slot item that is not a block filling a slot of the usage it is directly inside.
    /// </summary>
    /// <param name="slot">The slot.</param>
    private void VisitSlot(SlotSyntax slot)
    {
        if (slot.Items.Count == 0)
        {
            if (!declaringComponent)
            {
                Error(codes.BadSlot, $"'{SlotText(slot)}' marks where the caller's nodes go, so it can only be written in a component", slot.Span);
            }

            return;
        }

        if (slot.Name is null)
        {
            ReportBareBlock(slot);
        }
        else
        {
            Error(codes.BadSlot, $"a block that fills the slot '{slot.Name}' is written directly in the body of a component usage", SlotNameSpan(slot), "move it up so that it is a direct child of the component, or remove the block to declare a placeholder");
        }

        VisitSlotContent(slot);
    }

    private string SlotText(SlotSyntax slot)
        => slot.Name is null ? "slot" : "slot " + slot.Name;

    private void ReportBareBlock(SlotSyntax slot)
        => Error(codes.BadSlot, "a bare 'slot' cannot have a block", SlotNameSpan(slot), "write the content directly in the body of the component usage, or name the slot to fill");

    /// <summary>
    /// Visits the block of a slot in the scope of the caller.
    /// </summary>
    /// <param name="slot">The slot.</param>
    private void VisitSlotContent(SlotSyntax slot)
    {
        Push();
        HoistBody(slot.Items);
        foreach (NodeItemSyntax item in slot.Items)
        {
            if (item is PropertyItemSyntax or TwoWayBindingSyntax or StateBlockSyntax or ShortcutSyntax or NodeStatementSyntax { Statement: HandlerSyntax })
            {
                Error(codes.BadSlot, "the block of a slot holds nodes, so this line applies to nothing", item.Span, "write it on a node inside the block, or in the body of the component usage");
            }
            else
            {
                ReportMisplaced(item, new(NodeOwner.SlotContent, null, null), "applies to a node, and the block of a slot is not one", "write it on a node inside the block");
            }

            VisitNodeItem(item, new(NodeOwner.SlotContent, null, null));
        }

        Pop();
    }

    /// <summary>
    /// Visits the body of a component usage, checking the slots it fills and whether the component takes its other nodes.
    /// </summary>
    /// <param name="element">The usage.</param>
    /// <param name="component">The component symbol.</param>
    /// <param name="context">The context of the usage.</param>
    private void VisitUsageItems(NodeElementSyntax element, Symbol component, NodeContext context)
    {
        if (component.Resolved.Syntax is not ComponentSyntax syntax)
        {
            VisitNodeItems(element.Items, context);
            return;
        }

        IReadOnlyList<SlotSyntax> placeholders = Placeholders(syntax);
        List<string> named = [.. placeholders.Select(slot => slot.Name).OfType<string>().Distinct()];
        bool takesContent = placeholders.Any(slot => slot.Name is null);
        bool reportedContent = false;
        HashSet<string> filled = new(StringComparer.Ordinal);
        bool singleRoot = RootOf(component, []).Shape != ComponentRootShape.Never;
        if (!singleRoot && element.DefaultEvent is { } handler)
        {
            ReportNoRoot(element.Name, handler.Span, codes.UnknownMember);
        }

        foreach (NodeItemSyntax item in element.Items)
        {
            if (item is SlotSyntax { Items.Count: > 0 } filling)
            {
                CheckFilling(filling, element.Name, named, filled);
                VisitSlotContent(filling);
                continue;
            }

            bool rootPart = item is NodeElementSyntax candidate && IsRootPart(candidate, context.Widget);
            if (!rootPart && !IsContent(item, context))
            {
                if (!singleRoot && item is not (NodeStatementSyntax { Statement: not HandlerSyntax } or SlotSyntax or TemplateSyntax))
                {
                    ReportNoRoot(element.Name, item.Span, item is NodeElementSyntax or PartBlockSyntax ? codes.BadStyle : codes.UnknownMember);
                }
            }
            else if (rootPart)
            {
                NodeElementSyntax part = (NodeElementSyntax)item;
                VisitPart(part.Name, TextSpan(part.Span.Start.Offset, part.Name.Length), part.Items, context);
                continue;
            }
            else if (!takesContent && !reportedContent)
            {
                reportedContent = true;
                SourceSpan span = item is NodeElementSyntax node ? TextSpan(node.Span.Start.Offset, node.Name.Length) : item.Span;
                Error(codes.BadSlot, $"'{element.Name}' has no unnamed slot, so it cannot be given content", span, named.Count > 0 ? $"fill one of its slots ({string.Join(", ", named)}) with 'slot {named[0]}' and a block, or add 'slot' to the component" : $"add 'slot' to the component '{component.Name}' where the content belongs");
            }

            VisitNodeItem(item, context);
        }
    }

    private void ReportNoRoot(string component, SourceSpan span, string code)
        => Error(code, $"'{component}' does not have a single root node, so lines that apply to the root cannot be used on it", span, "give the component one root node, such as a Column, or pass what it needs as parameters");

    private bool IsRootPart(NodeElementSyntax element, WidgetInfo? root)
        => root is not null
            && !element.Name.Contains('.', StringComparison.Ordinal)
            && element.Arguments.Count == 0
            && element.DefaultEvent is null
            && element.Items.All(item => item is PropertyItemSyntax or StateBlockSyntax)
            && (element.Items.Count > 0 || widgets.Find(element.Name) is null)
            && services.StyleParts.TryGetKind(root.Name, out SceneWidgetKind kind)
            && services.StyleParts.IsPart(kind, element.Name);

    private bool IsContent(NodeItemSyntax item, NodeContext context)
        => item switch
        {
            NodeIfSyntax or NodeForSyntax or NodeMatchSyntax or SlotSyntax => true,
            NodeElementSyntax element => widgets.Find(element.Name) is not null || element.Name.Contains('.', StringComparison.Ordinal) || Peek(element.Name, scope)?.Resolved.Kind == SymbolKind.Component || !IsPartUse(element, context),
            _ => false,
        };

    private void CheckFilling(SlotSyntax filling, string component, List<string> named, HashSet<string> filled)
    {
        if (filling.Name is not { } name)
        {
            ReportBareBlock(filling);
            return;
        }

        SourceSpan span = SlotNameSpan(filling);
        if (!filled.Add(name))
        {
            Error(codes.BadSlot, $"the slot '{name}' is filled twice", span, "put everything for the slot in one block");
        }
        else if (!named.Contains(name))
        {
            IReadOnlyList<string> near = named.Nearest(name);
            Error(codes.BadSlot, $"'{component}' has no slot '{name}'", span, DidYouMean(near) ?? (named.Count > 0 ? $"its named slots are {string.Join(", ", named)}" : "it has no named slots"), Suggest(near, span, name));
        }
    }
}
