namespace Markwardt.ControlScript;

/// <summary>
/// The <c>Hotkey</c> handle returned by <c>Desktop.RegisterHotkey</c>.
/// </summary>
/// <param name="registration">The backend registration.</param>
/// <param name="onRelease">Called once when the hotkey is unregistered.</param>
internal sealed class HotkeyValue(IAsyncDisposable registration, Action onRelease) : HandleValue, IAsyncDisposable
{
    private int released;

    /// <inheritdoc />
    public override string TypeName => "Hotkey";

    /// <summary>
    /// Gets whether the hotkey is still registered.
    /// </summary>
    public bool IsRegistered => Volatile.Read(ref released) == 0;

    /// <summary>
    /// Releases the hotkey; calling it again does nothing.
    /// </summary>
    /// <returns>A task completing when the grab is released.</returns>
    public async ValueTask Unregister()
    {
        if (Interlocked.Exchange(ref released, 1) == 0)
        {
            try
            {
                await registration.DisposeAsync();
            }
            finally
            {
                onRelease();
            }
        }
    }

    /// <inheritdoc />
    public ValueTask DisposeAsync()
        => Unregister();
}
