namespace Markwardt.AutoSystem;

/// <summary>The computer was locked or unlocked.</summary>
/// <param name="Locked">Whether it is locked now.</param>
public sealed record LockChangedEvent(bool Locked) : CompositorEvent;
