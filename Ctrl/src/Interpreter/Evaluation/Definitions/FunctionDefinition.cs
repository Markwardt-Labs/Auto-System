namespace Markwardt.ControlScript;

/// <summary>
/// A function declaration with its annotations as metadata.
/// </summary>
internal sealed record FunctionDefinition : Definition
{
    /// <inheritdoc />
    public override string KindName => "Function";

    /// <summary>
    /// Gets the declaration.
    /// </summary>
    public required FunctionDeclarationSyntax Syntax { get; init; }

    /// <summary>
    /// Gets the callable value of the function.
    /// </summary>
    public required ScriptFunction Function { get; init; }

    /// <summary>
    /// Gets whether calls made while one runs are ignored (<c>@Exclusive</c>).
    /// </summary>
    public bool IsExclusive { get; init; }

    /// <summary>
    /// Gets whether calls run one at a time in arrival order (<c>@Queued</c>).
    /// </summary>
    public bool IsQueued { get; init; }

    /// <summary>
    /// Gets the delay of <c>@Debounced(delay)</c>, or <see langword="null" />.
    /// </summary>
    public DurationValue? DebounceDelay { get; init; }
}
