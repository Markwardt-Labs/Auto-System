namespace Markwardt.ControlScript;

/// <summary>
/// A stand-in for a handle that only the runtime can supply, such as <c>thisWindow</c> outside a window body.
/// </summary>
/// <param name="typeName">The handle type it stands for.</param>
internal sealed class PlaceholderHandle(string typeName) : HandleValue
{
    /// <inheritdoc />
    public override string TypeName { get; } = typeName;
}
