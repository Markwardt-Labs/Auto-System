namespace Markwardt.ControlScript;

/// <summary>
/// A module imported under an alias (<c>import "Library" as Alias</c>): its public names are members.
/// </summary>
/// <param name="alias">The alias.</param>
/// <param name="module">The imported module.</param>
internal sealed class ModuleValue(string alias, IScriptModule module) : TypeValue
{
    /// <inheritdoc />
    public override string Name { get; } = alias;

    /// <inheritdoc />
    public override string TypeName => "Module";

    /// <summary>
    /// Gets the imported module.
    /// </summary>
    public IScriptModule Module { get; } = module;

    /// <inheritdoc />
    public override ScriptValue GetMember(string name)
    {
        Variable? variable = Module.FindExport(name);
        if (variable is null)
        {
            throw ScriptException.TypeError($"Module {Name} has no public member '{name}'.{Module.Exports.Select(export => export.Name).DidYouMean(name)}");
        }

        return variable.Read();
    }
}
