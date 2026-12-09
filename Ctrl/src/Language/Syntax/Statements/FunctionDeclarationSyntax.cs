namespace Markwardt.ControlScript;

/// <summary>
/// A function declaration.
/// </summary>
internal sealed record FunctionDeclarationSyntax : StatementSyntax
{
    /// <summary>
    /// The annotations written before `function`.
    /// </summary>
    public IReadOnlyList<AnnotationSyntax> Annotations { get; init; } = [];

    /// <summary>
    /// True when marked `private`.
    /// </summary>
    public bool IsPrivate { get; init; }

    /// <summary>
    /// The function name.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// The parameters.
    /// </summary>
    public required IReadOnlyList<ParameterSyntax> Parameters { get; init; }

    /// <summary>
    /// The return annotation after `-&gt;`, if written.
    /// </summary>
    public TypeSyntax? ReturnType { get; init; }

    /// <summary>
    /// The function body.
    /// </summary>
    public required BodySyntax Body { get; init; }

    /// <summary>
    /// The doc comment lines attached to the function.
    /// </summary>
    public string? Documentation { get; init; }
}
