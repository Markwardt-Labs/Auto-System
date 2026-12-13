namespace Markwardt.ControlScript;

/// <summary>
/// A parameter of a built-in function.
/// </summary>
internal sealed record BuiltinParameter
{
    /// <summary>
    /// Gets the lowerCamelCase name.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// Gets the default value, or <see langword="null" /> when there is none.
    /// </summary>
    public ScriptValue? Default { get; init; }

    /// <summary>
    /// Gets the declared type name (<c>KeyStyle</c>, <c>List&lt;WindowButton&gt;</c>, <c>Duration?</c>), written <c>name: Type</c> in a signature, or <see langword="null" /> when the parameter is untyped. Only enumeration and record types are enforced by the interpreter, as the expected type of a <c>.Member</c> shorthand.
    /// </summary>
    public string? TypeName { get; init; }

    /// <summary>
    /// Gets whether the parameter may be left out without a default (written <c>name?</c>); the function then sees <see cref="NullValue"/> and can tell it was absent.
    /// </summary>
    public bool IsOptional { get; init; }

    /// <summary>
    /// Gets whether the parameter collects the remaining positional arguments into a list.
    /// </summary>
    public bool IsRest { get; init; }

    /// <summary>
    /// Gets whether the parameter stands for arbitrary named arguments, which are collected in <see cref="BoundArguments.ExtraNamed"/> (written <c>**name</c>).
    /// </summary>
    public bool IsNamedCollector { get; init; }

    /// <summary>
    /// Gets whether the parameter can only be passed by name (every parameter after a rest parameter).
    /// </summary>
    public bool IsNamedOnly { get; init; }

    /// <summary>
    /// Gets whether the parameter must be given.
    /// </summary>
    public bool IsRequired => Default is null && !IsOptional && !IsRest && !IsNamedCollector;

    /// <summary>
    /// Formats the parameter as written in a signature.
    /// </summary>
    /// <returns>The signature text.</returns>
    public string ToSignature()
    {
        string name = IsOptional && Default is null && !IsRest && !IsNamedCollector ? Name + "?" : Name;
        string label = TypeName is null ? name : $"{name}: {TypeName}";
        return IsRest || IsNamedCollector ? $"...{label}" : Default is not null ? $"{label} = {Default.Describe()}" : label;
    }
}
