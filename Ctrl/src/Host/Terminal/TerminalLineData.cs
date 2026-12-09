namespace Markwardt.ControlScript;

/// <summary>
/// One row of a snapshot as the runs that need painting.
/// </summary>
internal sealed record TerminalLineData
{
    /// <summary>
    /// Gets the runs in column order, without runs of blank cells on the default background.
    /// </summary>
    public required IReadOnlyList<TerminalRunData> Runs { get; init; }
}
