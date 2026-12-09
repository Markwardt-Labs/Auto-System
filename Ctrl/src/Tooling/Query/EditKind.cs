namespace Markwardt.ControlScript;

/// <summary>
/// The structural edit operations of <c>ctrl edit</c>.
/// </summary>
internal enum EditKind
{
    /// <summary>
    /// Replaces an entity, function, test or named node subtree with new text.
    /// </summary>
    Replace,

    /// <summary>
    /// Inserts new text after a target.
    /// </summary>
    InsertAfter,

    /// <summary>
    /// Inserts new text before a target.
    /// </summary>
    InsertBefore,

    /// <summary>
    /// Deletes a target.
    /// </summary>
    Delete,

    /// <summary>
    /// Sets one property of a window, component, tray, application or named node to an expression.
    /// </summary>
    Set,
}
