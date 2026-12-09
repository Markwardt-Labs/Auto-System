namespace Markwardt.ControlScript;

/// <summary>
/// The value of an entity name (<c>MainWindow</c>, <c>Tick</c>, <c>Card</c>, ...): holds the definition, and the runtime layer attaches the live members.
/// </summary>
/// <param name="definition">The definition.</param>
internal sealed class EntityValue(Definition definition) : TypeValue
{
    /// <inheritdoc />
    public override string Name => Definition.Name;

    /// <inheritdoc />
    public override string TypeName => Definition.KindName;

    /// <summary>
    /// Gets the definition.
    /// </summary>
    public Definition Definition { get; } = definition;

    /// <summary>
    /// Gets or sets the runtime object that answers member reads; <see langword="null" /> while the entity is not running.
    /// </summary>
    public IEntityMembers? Members { get; set; }

    /// <inheritdoc />
    public override ScriptValue GetMember(string name)
        => Members is null
            ? throw ScriptException.UnsupportedError($"{Name}.{name} is not available: the {Definition.KindName.ToLowerInvariant()} {Name} has no running instance")
            : Members.GetMember(name);
}
