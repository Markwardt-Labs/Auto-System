namespace Markwardt.ControlScript;

/// <summary>
/// A `Name &lt;=&gt; target` two-way binding.
/// </summary>
internal sealed record TwoWayBindingSyntax : NodeItemSyntax
{
    /// <summary>
    /// The property name.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// The assignable target.
    /// </summary>
    public required ExpressionSyntax Target { get; init; }
}
