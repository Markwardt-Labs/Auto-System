namespace Markwardt.ControlScript;

/// <summary>
/// The child items a component usage passes to one slot of the component, with the frame of the caller, because slot content is evaluated in the caller's scope.
/// </summary>
/// <param name="Items">The caller's child items.</param>
/// <param name="Frame">The caller's frame.</param>
internal sealed record SlotContent(IReadOnlyList<NodeItemSyntax> Items, BuildFrame Frame);
