namespace Markwardt.ControlScript;

/// <summary>
/// A named <c>style</c> declared in a window or component body, as the value its name has in that scope.
/// </summary>
/// <param name="style">The style.</param>
/// <param name="blueprint">The composed declaration, which lets other styles extend this one.</param>
internal sealed class LocalStyleValue(SceneStyle style, StyleBlueprint? blueprint = null) : HandleValue
{
    /// <inheritdoc />
    public override string TypeName => "Style";

    /// <summary>
    /// Gets the style.
    /// </summary>
    public SceneStyle Style { get; } = style;

    /// <summary>
    /// Gets the composed declaration, or <see langword="null" /> when the style cannot be extended.
    /// </summary>
    public StyleBlueprint? Blueprint { get; } = blueprint;
}
