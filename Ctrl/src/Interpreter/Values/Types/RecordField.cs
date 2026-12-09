namespace Markwardt.ControlScript;

/// <summary>
/// A field of a record type.
/// </summary>
internal sealed record RecordField
{
    /// <summary>
    /// Gets the PascalCase field name.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// Gets the field type.
    /// </summary>
    public required ScriptType Type { get; init; }

    /// <summary>
    /// Gets the function evaluating the default each time a record is constructed, or <see langword="null" /> for a required field.
    /// </summary>
    public Func<ScriptValue>? Default { get; init; }

    /// <summary>
    /// Gets whether the field identifies the record in lists.
    /// </summary>
    public bool IsKey { get; init; }

    /// <summary>
    /// Gets the earlier names of the field that old data may still use.
    /// </summary>
    public IReadOnlyList<string> FormerlyNames { get; init; } = [];

    /// <summary>
    /// Gets the documentation summary.
    /// </summary>
    public string Summary { get; init; } = string.Empty;

    /// <summary>
    /// Gets whether the field must be given.
    /// </summary>
    public bool IsRequired => Default is null;
}
