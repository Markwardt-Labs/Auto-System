namespace Markwardt.ControlScript;

/// <summary>
/// An entity or named node that a command refers to by name, with where it lives in its file.
/// </summary>
internal sealed record TargetInfo
{
    /// <summary>
    /// Gets the name the target is addressed by: a top-level name, or a node path such as <c>MainWindow.AddButton</c>.
    /// </summary>
    public required string Path { get; init; }

    /// <summary>
    /// Gets the kind of the target, such as <c>function</c>, <c>window</c> or <c>Button</c>.
    /// </summary>
    public required string Kind { get; init; }

    /// <summary>
    /// Gets the syntax of the target.
    /// </summary>
    public required SyntaxNode Syntax { get; init; }

    /// <summary>
    /// Gets the symbol the target declares, or null for unnamed entities such as the application block.
    /// </summary>
    public Symbol? Symbol { get; init; }

    /// <summary>
    /// Gets the module the target is in.
    /// </summary>
    public required ModuleInfo Module { get; init; }

    /// <summary>
    /// Gets the offset of the first character of the first line of the target, including its doc comment and annotations.
    /// </summary>
    public required int Start { get; init; }

    /// <summary>
    /// Gets the offset just after the last character of the target.
    /// </summary>
    public required int End { get; init; }

    /// <summary>
    /// Gets the first line of the target, starting at its doc comment.
    /// </summary>
    public required int StartLine { get; init; }

    /// <summary>
    /// Gets the last line of the target.
    /// </summary>
    public required int EndLine { get; init; }

    /// <summary>
    /// Gets the indentation, in columns, of the first line of the target.
    /// </summary>
    public required int Indent { get; init; }
}
