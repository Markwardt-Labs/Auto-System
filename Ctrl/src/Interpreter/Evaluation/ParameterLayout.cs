namespace Markwardt.ControlScript;

/// <summary>
/// What the parameters of a declaration say on their own, worked out once and shared by every function made from it, so that making a closure does not work it out again.
/// </summary>
/// <param name="syntaxes">The parameter syntax.</param>
internal sealed class ParameterLayout(IReadOnlyList<ParameterSyntax> syntaxes)
{
    /// <summary>
    /// Gets how many positional arguments a caller must pass: the parameters without a default. A required parameter after a rest parameter can never be passed by position.
    /// </summary>
    public int RequiredArgumentCount { get; } = syntaxes.SkipWhile(parameter => !parameter.IsRest).Any(parameter => !parameter.IsRest && parameter.Default is null)
        ? int.MaxValue
        : syntaxes.Count(parameter => !parameter.IsRest && parameter.Default is null);

    /// <summary>
    /// Gets the position of the rest parameter, or -1.
    /// </summary>
    public int RestIndex { get; } = syntaxes.TakeWhile(parameter => !parameter.IsRest).Count() is int before && before < syntaxes.Count ? before : -1;

    /// <summary>
    /// Gets the resolved parameters when no parameter is annotated, or <see langword="null" /> when an annotation makes them depend on the scope of the function.
    /// </summary>
    public IReadOnlyList<ScriptParameter>? Untyped { get; } = syntaxes.Any(parameter => parameter.Type is not null)
        ? null
        : [.. syntaxes.Select(syntax => new ScriptParameter { Name = syntax.Name, Syntax = syntax, IsRest = syntax.IsRest, Default = syntax.Default })];
}
