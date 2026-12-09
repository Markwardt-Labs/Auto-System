namespace Markwardt.ControlScript;

/// <summary>
/// One property of a widget: where it lands on the scene node and which type its expression expects.
/// </summary>
internal sealed record UiWidgetPropertyInfo
{
    /// <summary>
    /// Gets the property name as written in scripts.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// Gets where the value is stored.
    /// </summary>
    public UiWidgetPropertyTarget Target { get; init; } = UiWidgetPropertyTarget.Scene;

    /// <summary>
    /// Gets the type the position expects, used to resolve <c>.Member</c> shorthands, or <see langword="null" />.
    /// </summary>
    public ScriptType? Expected { get; init; }

    /// <summary>
    /// Gets whether the user can change the property, so <c>&lt;=&gt;</c> writes the change back.
    /// </summary>
    public bool TwoWay { get; init; }
}
