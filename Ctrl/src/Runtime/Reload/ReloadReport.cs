namespace Markwardt.ControlScript;

/// <summary>
/// The result of a hot reload: what changed, or why the new version was rejected while the running one stays active.
/// </summary>
internal sealed record ReloadReport
{
    /// <summary>
    /// Gets whether the new version replaced the running one.
    /// </summary>
    public required bool Applied { get; init; }

    /// <summary>
    /// Gets the files of the rejected version, so that they are watched and a fix in one of them is picked up; empty when the reload was applied.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public IReadOnlyList<string> AttemptedFiles { get; init; } = [];

    /// <summary>
    /// Gets why the reload was rejected, or <see langword="null" /> when it was applied.
    /// </summary>
    public string? RejectedReason { get; init; }

    /// <summary>
    /// Gets the diagnostics that rejected the reload.
    /// </summary>
    public IReadOnlyList<Diagnostic> Diagnostics { get; init; } = [];

    /// <summary>
    /// Gets the entities (<c>Kind Name</c>) the new version added.
    /// </summary>
    public IReadOnlyList<string> EntitiesAdded { get; init; } = [];

    /// <summary>
    /// Gets the entities (<c>Kind Name</c>) the new version removed.
    /// </summary>
    public IReadOnlyList<string> EntitiesRemoved { get; init; } = [];

    /// <summary>
    /// Gets the states that kept their values.
    /// </summary>
    public IReadOnlyList<string> StatesKept { get; init; } = [];

    /// <summary>
    /// Gets the states the new version declares that did not exist.
    /// </summary>
    public IReadOnlyList<string> StatesNew { get; init; } = [];

    /// <summary>
    /// Gets the states of the old version that the new version no longer declares.
    /// </summary>
    public IReadOnlyList<string> StatesDropped { get; init; } = [];

    /// <summary>
    /// Gets the states that were reset to their initializer, with the reason.
    /// </summary>
    public IReadOnlyList<ReloadReset> StatesReset { get; init; } = [];

    /// <summary>
    /// Gets the functions whose text changed.
    /// </summary>
    public IReadOnlyList<string> FunctionsChanged { get; init; } = [];

    /// <summary>
    /// Gets the windows that were rebuilt.
    /// </summary>
    public IReadOnlyList<string> WindowsRebuilt { get; init; } = [];

    /// <summary>
    /// Gets the warnings: a state that held data and was dropped or reset.
    /// </summary>
    public IReadOnlyList<string> Warnings { get; init; } = [];
}
