namespace Markwardt.AutoSystem;

/// <summary>The focused application window changed.</summary>
/// <param name="Id">The identifier of the newly focused window.</param>
public sealed record FocusChangedEvent(int Id) : CompositorEvent;
