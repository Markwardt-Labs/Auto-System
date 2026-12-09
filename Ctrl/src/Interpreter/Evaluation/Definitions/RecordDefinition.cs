namespace Markwardt.ControlScript;

/// <summary>
/// A record declaration and the record type created from it.
/// </summary>
internal sealed record RecordDefinition : Definition
{
    /// <inheritdoc />
    public override string KindName => "Record";

    /// <summary>
    /// Gets the declaration.
    /// </summary>
    public required RecordSyntax Syntax { get; init; }

    /// <summary>
    /// Gets the record type.
    /// </summary>
    public required RecordType Type { get; init; }
}
