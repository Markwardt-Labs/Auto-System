namespace Markwardt.ControlScript;

/// <summary>
/// A built-in property: a constant of a namespace (<c>Math.Pi</c>) or a property of a type's values (<c>text.Length</c>).
/// </summary>
internal sealed record BuiltinProperty
{
    /// <summary>
    /// Gets the namespace or type name.
    /// </summary>
    public required string Owner { get; init; }

    /// <summary>
    /// Gets the PascalCase name.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// Gets the reader; it receives the value for an instance property and <see langword="null" /> for a static one.
    /// </summary>
    public required Func<ScriptValue?, ScriptValue> Getter { get; init; }

    /// <summary>
    /// Gets the reader that returns its value in a slot, or <see langword="null" /> when only <see cref="Getter"/> exists. The bytecode machine uses it so that an integer, a number or a condition is never boxed.
    /// </summary>
    public Func<ScriptValue?, Slot>? SlotGetter { get; init; }

    /// <summary>
    /// Gets whether it belongs to the namespace rather than to the values of a type.
    /// </summary>
    public bool IsStatic { get; init; }

    /// <summary>
    /// Gets the documentation summary.
    /// </summary>
    public string Summary { get; init; } = string.Empty;

    /// <summary>
    /// Gets the owner-qualified name.
    /// </summary>
    public string QualifiedName => $"{Owner}.{Name}";
}
