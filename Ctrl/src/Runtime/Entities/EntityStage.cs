namespace Markwardt.ControlScript;

/// <summary>
/// The entities of a new version of a program, evaluated and created but not yet in effect, so that a reload can still be abandoned after everything about them that can fail has run.
/// </summary>
internal sealed record EntityStage
{
    /// <summary>
    /// Gets the program the entities belong to.
    /// </summary>
    public required IScriptProgram Program { get; init; }

    /// <summary>
    /// Gets the timer, service and tray definitions of the program by name.
    /// </summary>
    public required IReadOnlyDictionary<string, Definition> Definitions { get; init; }

    /// <summary>
    /// Gets the entities that are new or replace a running one, which have not been launched. It is emptied when the stage is committed or discarded.
    /// </summary>
    public Dictionary<string, IEntityRuntime> Created { get; } = new(StringComparer.Ordinal);
}
