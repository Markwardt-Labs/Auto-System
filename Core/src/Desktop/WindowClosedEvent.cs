namespace Markwardt.AutoSystem;

/// <summary>A window was unmapped.</summary>
/// <param name="Id">The identifier of the window.</param>
public sealed record WindowClosedEvent(int Id) : CompositorEvent;
