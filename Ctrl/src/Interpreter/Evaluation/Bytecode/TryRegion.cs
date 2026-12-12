namespace Markwardt.ControlScript;

/// <summary>
/// Code that an error is caught in: where execution goes on when something in the ranges throws.
/// </summary>
internal sealed record TryRegion
{
    /// <summary>
    /// Gets the instructions covered, as start (included) and end (excluded).
    /// </summary>
    public required IReadOnlyList<(int Start, int End)> Ranges { get; init; }

    /// <summary>
    /// Gets where a script error or a cancellation goes on, or -1 when the region has no <c>catch</c>.
    /// </summary>
    public required int CatchTarget { get; init; }

    /// <summary>
    /// Gets where any other failure goes on, which runs the <c>finally</c> body and throws again, or -1 when the region has none.
    /// </summary>
    public required int FinallyTarget { get; init; }

    /// <summary>
    /// Gets the hidden slot that holds the scope to go back to.
    /// </summary>
    public required int ScopeSlot { get; init; }

    /// <summary>
    /// Gets the hidden slot that takes the failure.
    /// </summary>
    public required int ErrorSlot { get; init; }

    /// <summary>
    /// Gets the first iterator slot opened inside the region, which an error closes along with every one after it.
    /// </summary>
    public required int IteratorBase { get; init; }

    /// <summary>
    /// Tells whether an instruction is covered.
    /// </summary>
    /// <param name="instruction">The instruction number.</param>
    /// <returns>Whether it is in the ranges.</returns>
    public bool Covers(int instruction)
    {
        foreach ((int start, int end) in Ranges)
        {
            if (instruction >= start && instruction < end)
            {
                return true;
            }
        }

        return false;
    }
}
