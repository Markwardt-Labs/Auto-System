namespace Markwardt.ControlScript;

internal sealed partial class ModuleChecker
{
    /// <summary>
    /// Reports a line that applies to a node, written where there is no node for it to apply to.
    /// </summary>
    /// <param name="item">The item.</param>
    /// <param name="context">What the item belongs to.</param>
    /// <param name="reason">Why there is no node, which completes the message.</param>
    /// <param name="hint">Where to write it instead.</param>
    /// <param name="stylesApply">Whether an unnamed style written here does apply to something.</param>
    /// <returns>True when the item was reported.</returns>
    private bool ReportMisplaced(NodeItemSyntax item, NodeContext context, string reason, string hint, bool stylesApply = false)
    {
        string? what = item switch
        {
            PropertyItemSyntax property => $"the property '{property.Name}'",
            TwoWayBindingSyntax twoWay => $"the binding of '{twoWay.Name}'",
            NodeStatementSyntax { Statement: HandlerSyntax handler } => $"the handler 'on {handler.EventName}'",
            NodeStatementSyntax { Statement: StyleSyntax { Name: null } } when !stylesApply => "an unnamed style",
            StateBlockSyntax block => $"the '{block.State}' state block",
            NodeElementSyntax element when IsStrayPart(element, context) => $"the part block '{element.Name}'",
            _ => null,
        };
        if (what is null)
        {
            return false;
        }

        Error(codes.MisplacedNodeLine, $"{what} {reason}, so it would be ignored", PlacementSpan(item), hint);
        return true;
    }

    private SourceSpan PlacementSpan(NodeItemSyntax item)
        => item switch
        {
            PropertyItemSyntax property => TextSpan(property.Span.Start.Offset, property.Name.Length),
            TwoWayBindingSyntax twoWay => TextSpan(twoWay.Span.Start.Offset, twoWay.Name.Length),
            NodeElementSyntax element => TextSpan(element.Span.Start.Offset, element.Name.Length),
            _ => item.Span,
        };

    private bool IsStrayPart(NodeElementSyntax element, NodeContext context)
    {
        if (element.Items.Count == 0
            || element.Arguments.Count > 0
            || element.DefaultEvent is not null
            || element.Name.Contains('.', StringComparison.Ordinal)
            || !element.Items.All(item => item is PropertyItemSyntax or StateBlockSyntax or TwoWayBindingSyntax)
            || widgets.Find(element.Name) is not null
            || Peek(element.Name, scope)?.Resolved.Kind == SymbolKind.Component)
        {
            return false;
        }

        string? widget = context.Owner == NodeOwner.Window ? "Window" : context.Widget?.Name;
        return context.Lenient || (widget is not null && services.StyleParts.TryGetKind(widget, out SceneWidgetKind kind) && services.StyleParts.IsPart(kind, element.Name));
    }

    private void CheckTemplatePlacement(TemplateSyntax template, NodeContext context)
    {
        // An unknown node has already been reported, and nothing can be said about what it takes.
        if (context is { Owner: NodeOwner.Element, Component: null, Widget: null, Lenient: true, Name: not null })
        {
            return;
        }

        (string word, string widget, string made) = template.Kind == TemplateKind.Item ? ("item", "ListView", "rows") : ("cell", "TableColumn", "cells");
        if (context is { InBlock: false, Component: null, Owner: NodeOwner.Element } && context.Widget?.Name == widget)
        {
            return;
        }

        Error(codes.MisplacedNodeLine, $"'{word}' makes the {made} of a {widget}, so it would be ignored here", TextSpan(template.Span.Start.Offset, word.Length), $"write it directly in the body of a {widget}");
    }

    private void CheckRepeatedTemplates(NodeElementSyntax element, WidgetInfo widget)
    {
        TemplateKind? kind = widget.Name switch
        {
            "ListView" => TemplateKind.Item,
            "TableColumn" => TemplateKind.Cell,
            _ => null,
        };
        foreach (TemplateSyntax extra in element.Items.OfType<TemplateSyntax>().Where(template => template.Kind == kind).Skip(1))
        {
            string word = kind == TemplateKind.Item ? "item" : "cell";
            Error(codes.MisplacedNodeLine, $"this {widget.Name} already has an '{word}' template, so this one would be ignored", TextSpan(extra.Span.Start.Offset, word.Length), "put all the nodes in one template");
        }
    }

    private void CheckTrayItem(NodeItemSyntax item, NodeContext context)
    {
        bool inEntry = context.InTray && context.Owner == NodeOwner.Element;
        (string Message, SourceSpan Span)? problem = item switch
        {
            NodeElementSyntax element when element.Name is not ("MenuItem" or "Menu" or "Separator") => ($"a tray menu is built from MenuItem, Menu and Separator, so '{element.Name}' would not work in one", PlacementSpan(element)),
            ShortcutSyntax => ("a tray has no window to take keys, so this shortcut would never run", item.Span),
            NodeStatementSyntax { Statement: StyleSyntax } or StateBlockSyntax => ("a tray is drawn by the desktop, so a style in it would be ignored", item.Span),
            NodeStatementSyntax { Statement: HandlerSyntax handler } when inEntry && handler.EventName != "Click" => ($"a tray menu runs only 'on Click', so 'on {handler.EventName}' would never run", item.Span),
            PropertyItemSyntax property when inEntry && property.Name is not ("Label" or "Title" or "Name" or "Checked" or "Enabled" or "Visible" or "Icon") => ($"a tray menu entry has only Label, Title, Checked, Enabled and Visible, so '{property.Name}' would be ignored", PlacementSpan(property)),
            _ => null,
        };
        if (problem is { } found)
        {
            Error(codes.MisplacedNodeLine, found.Message, found.Span);
        }
    }
}
