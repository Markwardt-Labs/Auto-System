namespace Markwardt.ControlScript;

/// <summary>
/// Where <c>Print</c> writes: the instance log and, when attached, a terminal.
/// </summary>
internal interface IOutput
{
    /// <summary>
    /// Writes one line.
    /// </summary>
    /// <param name="line">The line without a line ending.</param>
    /// <param name="cancellation">Cancels the write.</param>
    /// <returns>A task completing when the line is written.</returns>
    ValueTask Print(string line, CancellationToken cancellation = default);
}
