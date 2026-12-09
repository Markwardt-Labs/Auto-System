namespace Markwardt.ControlScript;

/// <summary>
/// Decides from the source of a component whether it has one fixed root node, so that the analyzer and the runtime agree on which usages are named and which accept lines that apply to the root.
/// </summary>
internal interface IComponentRootRule
{
    /// <summary>
    /// Classifies the root of a component: fixed when its body has exactly one node line and no <c>if</c>, <c>for</c>, <c>match</c> or slot placeholder beside it, and that line is itself fixed.
    /// </summary>
    /// <param name="component">The component declaration.</param>
    /// <param name="line">Classifies the single node line of the body: a widget is fixed, and a component has the classification of its own root.</param>
    /// <returns>The classification.</returns>
    ComponentRoot Classify(ComponentSyntax component, Func<NodeElementSyntax, ComponentRoot> line);
}

/// <inheritdoc />
internal sealed class ComponentRootRule : IComponentRootRule
{
    /// <inheritdoc />
    public ComponentRoot Classify(ComponentSyntax component, Func<NodeElementSyntax, ComponentRoot> line)
    {
        List<NodeElementSyntax> elements = [.. component.Items.OfType<NodeElementSyntax>()];
        bool varies = component.Items.Any(item => item is NodeIfSyntax or NodeForSyntax or NodeMatchSyntax or SlotSyntax { Items.Count: 0 });
        if (elements.Count >= 2 || (elements.Count == 0 && !varies))
        {
            return ComponentRoot.Never;
        }

        return varies ? ComponentRoot.Varying : line(elements[0]);
    }
}
