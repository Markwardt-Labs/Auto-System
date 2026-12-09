namespace Markwardt.ControlScript;

/// <summary>
/// A resolved parameter of a script function: what the command line binder and the evaluator need to know.
/// </summary>
internal sealed record ScriptParameter
{
    /// <summary>
    /// Gets the camelCase name.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// Gets the annotation, or <see langword="null" /> for an untyped parameter.
    /// </summary>
    public ScriptType? Type { get; init; }

    /// <summary>
    /// Gets whether the parameter collects the remaining positional arguments (its type is then the list type).
    /// </summary>
    public bool IsRest { get; init; }

    /// <summary>
    /// Gets the default expression, or <see langword="null" /> for a required parameter.
    /// </summary>
    public ExpressionSyntax? Default { get; init; }

    /// <summary>
    /// Gets the syntax of the parameter.
    /// </summary>
    public required ParameterSyntax Syntax { get; init; }

    /// <summary>
    /// Gets whether the caller must give a value.
    /// </summary>
    public bool IsRequired => Default is null && !IsRest;

    /// <summary>
    /// Gets the type of one collected value of a rest or list parameter, or the annotation otherwise.
    /// </summary>
    public ScriptType? ItemType => IsRest || Type?.Kind == ScriptTypeKind.List ? Type?.Element : Type;
}
