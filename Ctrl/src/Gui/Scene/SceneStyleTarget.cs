namespace Markwardt.ControlScript;

/// <summary>
/// What a style is tied to with <c>for</c>: a built-in widget kind, or a component by name.
/// </summary>
internal sealed record SceneStyleTarget
{
    /// <summary>
    /// Gets the widget kind, or null when the target is a component.
    /// </summary>
    public SceneWidgetKind? Kind { get; init; }

    /// <summary>
    /// Gets the component name, or null when the target is a widget kind.
    /// </summary>
    public string? Component { get; init; }

    /// <summary>
    /// Gets the module that declares the component, which tells components of the same name apart, or null for a component of that name from any module.
    /// </summary>
    public string? Module { get; init; }

    /// <summary>
    /// Determines whether a node is a target of the style.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <returns>True when the node has the widget kind, or is the root of the component.</returns>
    public bool Matches(SceneNode node)
        => Kind is SceneWidgetKind kind ? node.Kind == kind : Component is not null && node.Components.Any(component => component.Name == Component && (Module is null || component.Module == Module));

    /// <inheritdoc />
    public override string ToString()
        => Kind?.ToString() ?? Component ?? string.Empty;
}
