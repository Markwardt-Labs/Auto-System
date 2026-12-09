namespace Markwardt.ControlScript;

/// <summary>
/// A value that answers <c>value[index]</c> itself, such as the node set of repeated content, which is indexed by an item's key.
/// </summary>
internal interface IIndexable
{
    /// <summary>
    /// Reads the element at an index.
    /// </summary>
    /// <param name="index">The index value.</param>
    /// <returns>The element.</returns>
    ScriptValue GetIndex(ScriptValue index);
}
