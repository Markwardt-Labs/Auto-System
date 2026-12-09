namespace Markwardt.ControlScript;

/// <summary>
/// The <c>AccessibleElement</c> handle: a snapshot of one element taken when it was found, plus its address for later reads and actions.
/// </summary>
/// <param name="info">The snapshot.</param>
internal sealed class AccessibleElementValue(AccessibleInfo info) : HandleValue
{
    /// <summary>
    /// Gets the snapshot taken when the element was found.
    /// </summary>
    public AccessibleInfo Info { get; } = info;

    /// <inheritdoc />
    public override string TypeName => "AccessibleElement";
}
