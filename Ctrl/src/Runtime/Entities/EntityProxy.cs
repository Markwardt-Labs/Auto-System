namespace Markwardt.ControlScript;

/// <summary>
/// The members attached to the value of an entity name. It resolves the live entity by name on every read, so the values of both the running and a reloaded program answer from the same timer or service.
/// </summary>
/// <param name="host">The entity host that owns the live entities.</param>
/// <param name="kind">The kind, for messages.</param>
/// <param name="name">The entity name.</param>
/// <param name="staged">The entities waiting to take effect, which the program they were staged for sees before the live ones.</param>
internal sealed class EntityProxy(IEntityHost host, string kind, string name, IReadOnlyDictionary<string, IEntityRuntime>? staged = null) : IEntityMembers
{
    /// <inheritdoc />
    public ScriptValue GetMember(string member)
        => (staged?.GetValueOrDefault(name) ?? host.Find(name))?.GetMember(member) ?? throw ScriptException.UnsupportedError($"{name}.{member} is not available: the {kind.ToLowerInvariant()} {name} is not running in this version of the file");
}
