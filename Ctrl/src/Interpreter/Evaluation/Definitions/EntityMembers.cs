namespace Markwardt.ControlScript;

/// <summary>
/// The runtime side of an entity (an open window, a running timer, ...): supplies the members scripts read, such as <c>Tick.IsRunning</c> or <c>MainWindow.Title</c>.
/// </summary>
internal interface IEntityMembers
{
    /// <summary>
    /// Reads a member of the entity.
    /// </summary>
    /// <param name="name">The member name.</param>
    /// <returns>The value, which may be a function.</returns>
    ScriptValue GetMember(string name);
}
