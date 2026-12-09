namespace Markwardt.ControlScript;

/// <summary>
/// Something that reacts when a source it depends on may have changed.
/// </summary>
internal interface IReactiveObserver
{
    /// <summary>
    /// Called when a dependency changed. It must only mark and schedule work; it never recomputes or runs script code.
    /// </summary>
    void Invalidate();
}
