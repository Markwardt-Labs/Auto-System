namespace Markwardt.ControlScript;

/// <summary>
/// A set of related protocol methods.
/// </summary>
internal interface IIpcMethodGroup
{
    /// <summary>
    /// Adds the group's methods to a table.
    /// </summary>
    /// <param name="table">The table.</param>
    void Register(IIpcMethodTable table);
}
