namespace Markwardt.AutoSystem;

/// <summary>The agent query box was opened or closed on a monitor.</summary>
/// <param name="Open">Whether it is open now.</param>
/// <param name="Output">The monitor it is on.</param>
public sealed record QueryChangedEvent(bool Open, string Output) : CompositorEvent;
