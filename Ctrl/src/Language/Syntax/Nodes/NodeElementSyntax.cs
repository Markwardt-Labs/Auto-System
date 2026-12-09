namespace Markwardt.ControlScript;

/// <summary>
/// A node line such as `Button "Save" =&gt; Save()` with its body.
/// </summary>
internal sealed record NodeElementSyntax : NodeItemSyntax
{
    /// <summary>
    /// The widget or component name. A module-qualified name is its dotted text (`Kit.Card`), written with dots that touch both names, so the span starts with exactly this text.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// The arguments, the literal or name path of the shorthand forms as one argument.
    /// </summary>
    public IReadOnlyList<ArgumentSyntax> Arguments { get; init; } = [];

    /// <summary>
    /// How the arguments were written.
    /// </summary>
    public ArgumentForm Form { get; init; }

    /// <summary>
    /// The default event statement after `=&gt;`, if any.
    /// </summary>
    public StatementSyntax? DefaultEvent { get; init; }

    /// <summary>
    /// The body items.
    /// </summary>
    public IReadOnlyList<NodeItemSyntax> Items { get; init; } = [];
}
