namespace Markwardt.ControlScript;

/// <summary>
/// The outcome of a commit.
/// </summary>
/// <param name="Committed">Whether the writes were applied; false when a read was out of date.</param>
/// <param name="Changes">The changes that happened (removing an absent key is none).</param>
internal sealed record StoreCommitResult(bool Committed, IReadOnlyList<StoreChangeEvent> Changes);
