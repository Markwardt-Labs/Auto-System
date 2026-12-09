namespace Markwardt.ControlScript;

/// <summary>
/// One item of repeated content with the index it has in the items and the position it is shown at.
/// </summary>
/// <param name="Item">The item value.</param>
/// <param name="Index">The index of the item in the items.</param>
/// <param name="Position">The position the item is shown at, which differs from <paramref name="Index"/> for a sorted table, or <see langword="null" /> when it is the index.</param>
internal sealed record RepeatEntry(ScriptValue Item, int Index, int? Position = null)
{
    /// <summary>
    /// Gets the position the item is shown at.
    /// </summary>
    public int Shown => Position ?? Index;
}
