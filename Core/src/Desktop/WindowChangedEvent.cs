namespace Markwardt.AutoSystem;

/// <summary>A window changed title, size, position or state.</summary>
/// <param name="Window">The updated window.</param>
public sealed record WindowChangedEvent(WindowInfo Window) : CompositorEvent;
