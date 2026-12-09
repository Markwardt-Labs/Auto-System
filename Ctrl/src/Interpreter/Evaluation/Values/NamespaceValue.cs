namespace Markwardt.ControlScript;

/// <summary>
/// A built-in namespace such as <c>Math</c> or <c>Json</c>, whose members are registry functions and constants.
/// </summary>
/// <param name="name">The namespace name.</param>
/// <param name="registry">The registry that holds its members.</param>
internal sealed class NamespaceValue(string name, IBuiltinRegistry registry) : TypeValue
{
    /// <inheritdoc />
    public override string Name { get; } = name;

    /// <inheritdoc />
    public override string TypeName => "Namespace";

    /// <inheritdoc />
    public override ScriptValue GetMember(string name)
    {
        if (registry.FindProperty(Name, name) is BuiltinProperty property)
        {
            return property.Getter(null);
        }

        if (registry.FindFunction(Name, name) is BuiltinFunction function)
        {
            return new FunctionValue(new BuiltinCallable(function));
        }

        throw ScriptException.TypeError($"{Name} has no member '{name}'.{registry.SuggestMembers(Name, name).ToList().DidYouMean(name)}");
    }
}
