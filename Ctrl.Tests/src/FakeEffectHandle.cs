namespace Markwardt.ControlScript.Tests;

/// <summary>
/// The handle of a fake effect that reports its disposal.
/// </summary>
/// <param name="onDispose">Called when the handle is disposed.</param>
internal sealed class FakeEffectHandle(Action onDispose) : IDisposable
{
    public void Dispose()
        => onDispose();
}
