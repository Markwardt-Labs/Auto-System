namespace Markwardt.AutoSystem;

/// <summary>A window was mapped.</summary>
/// <param name="Window">The new window.</param>
public sealed record WindowOpenedEvent(WindowInfo Window) : CompositorEvent;
