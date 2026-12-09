namespace Markwardt.ControlScript;

/// <summary>
/// A `shortcut key with modifiers` item.
/// </summary>
internal sealed record ShortcutSyntax : NodeItemSyntax
{
    /// <summary>
    /// The key expression.
    /// </summary>
    public required ExpressionSyntax Key { get; init; }

    /// <summary>
    /// The modifier expression after `with`, if any.
    /// </summary>
    public ExpressionSyntax? Modifiers { get; init; }

    /// <summary>
    /// The action.
    /// </summary>
    public required BodySyntax Body { get; init; }
}
