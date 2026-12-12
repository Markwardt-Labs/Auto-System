namespace Markwardt.ControlScript;

/// <summary>
/// One step of a compiled pattern, run by the pattern instruction.
/// </summary>
internal sealed record PatternStep
{
    /// <summary>
    /// Gets the kind of step.
    /// </summary>
    public required PatternStepKind Kind { get; init; }

    /// <summary>
    /// Gets whether the pattern destructures (a declaration or a <c>for</c> loop) instead of testing, which makes a value of the wrong shape an error.
    /// </summary>
    public bool IsDestructuring { get; init; }

    /// <summary>
    /// Gets the number a step needs: an item count, an index or a flag.
    /// </summary>
    public int Count { get; init; }

    /// <summary>
    /// Gets how many items come before a rest.
    /// </summary>
    public int Before { get; init; }

    /// <summary>
    /// Gets how many items come after a rest.
    /// </summary>
    public int After { get; init; }

    /// <summary>
    /// Gets the place of an item among those after a rest.
    /// </summary>
    public int Offset { get; init; }

    /// <summary>
    /// Gets the name of an entry, a field, a record type or a member path.
    /// </summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>
    /// Gets the names a rest leaves out.
    /// </summary>
    public IReadOnlySet<string> Names { get; init; } = new HashSet<string>();
}
