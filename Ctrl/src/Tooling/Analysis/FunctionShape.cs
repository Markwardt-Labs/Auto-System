namespace Markwardt.ControlScript;

/// <summary>
/// What the analyzer knows about how a function value is called. A shape that comes from an annotation says what a caller passes, while a shape that comes from a function or lambda also says how many parameters it requires.
/// </summary>
internal sealed record FunctionShape
{
    /// <summary>
    /// Gets the positional parameter types: what a caller passes for an annotation, and the declared types of a function or lambda.
    /// </summary>
    public required IReadOnlyList<StaticType> Parameters { get; init; }

    /// <summary>
    /// Gets the type of each further argument when the function has a rest parameter, or null when it has none.
    /// </summary>
    public StaticType? Rest { get; init; }

    /// <summary>
    /// Gets the number of parameters the function requires, or null when the shape comes from an annotation.
    /// </summary>
    public int? Required { get; init; }

    /// <summary>
    /// Gets the type of the result, or unknown when it is not constrained or not known.
    /// </summary>
    public required StaticType Return { get; init; }

    /// <summary>
    /// Gets a value indicating whether the shape comes from an annotation, so calls through it are checked.
    /// </summary>
    public bool IsAnnotation => Required is null;

    /// <summary>
    /// Explains why a function of another shape cannot be used where this shape is expected.
    /// </summary>
    /// <param name="actual">The shape of the function that is given.</param>
    /// <returns>The reason, or null unless the analyzer can prove the function does not fit.</returns>
    public string? Mismatch(FunctionShape actual)
    {
        if (actual.Required > Parameters.Count)
        {
            return $"the function requires {Count(actual.Required.Value)}, but only {Count(Parameters.Count)} {(Parameters.Count == 1 ? "is" : "are")} passed to it";
        }

        for (int index = 0; index < Parameters.Count; index++)
        {
            StaticType? declared = index < actual.Parameters.Count ? actual.Parameters[index] : actual.Rest;
            if (declared is not null && !declared.Accepts(Parameters[index]))
            {
                return $"parameter {index + 1} of the function is {declared.Describe()}, but {Parameters[index].Describe()} is passed to it";
            }
        }

        return Return.Accepts(actual.Return) ? null : $"the function returns {actual.Return.Describe()}, but {Return.Describe()} is expected";
    }

    private string Count(int count)
        => count == 1 ? "1 argument" : count.ToString(CultureInfo.InvariantCulture) + " arguments";
}
