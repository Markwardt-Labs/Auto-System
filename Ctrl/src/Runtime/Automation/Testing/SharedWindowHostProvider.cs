namespace Markwardt.ControlScript;

/// <summary>
/// Lends the window hosts of one provider to several instance managers without letting any of them dispose it, so all tests of a run share one offscreen host.
/// </summary>
/// <param name="inner">The provider that owns the hosts.</param>
internal sealed class SharedWindowHostProvider(IWindowHostProvider inner) : IWindowHostProvider
{
    /// <inheritdoc />
    public GuiServices Services => inner.Services;

    /// <inheritdoc />
    public IWindowHost Get(bool headless)
        => inner.Get(headless);

    /// <inheritdoc />
    public ValueTask DisposeAsync()
        => ValueTask.CompletedTask;
}
