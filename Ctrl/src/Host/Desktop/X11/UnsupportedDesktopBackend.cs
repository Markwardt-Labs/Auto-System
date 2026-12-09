namespace Markwardt.ControlScript;

/// <summary>
/// The backend of a session that offers nothing (no session at all, or a Wayland session without a usable path): every operation throws <c>UnsupportedError</c> naming the capability and why it is missing.
/// </summary>
/// <param name="name">The backend name.</param>
/// <param name="reasons">Why each capability is missing, by capability name; capabilities without an entry get a generic reason.</param>
internal sealed class UnsupportedDesktopBackend(string name, IReadOnlyDictionary<string, string> reasons) : IDesktopBackend
{
    /// <inheritdoc />
    public string Name { get; } = name;

    /// <inheritdoc />
    public IReadOnlySet<string> Capabilities { get; } = new HashSet<string>(StringComparer.Ordinal);

    private ScriptException Unsupported(string capability)
        => ScriptException.UnsupportedError($"The {capability} capability is not available: {Reason(capability)}", MapValue.Of([new("Capability", capability)]));

    /// <inheritdoc />
    public string? Reason(string capability)
        => reasons.GetValueOrDefault(capability, "this desktop session does not provide it");

    /// <inheritdoc />
    public ValueTask<IReadOnlyList<DesktopDisplayInfo>> Displays(CancellationToken cancellation = default)
        => ValueTask.FromResult<IReadOnlyList<DesktopDisplayInfo>>([]);

    /// <inheritdoc />
    public ValueTask<IReadOnlyList<DesktopWindowInfo>> Windows(CancellationToken cancellation = default)
        => throw Unsupported("ListWindows");

    /// <inheritdoc />
    public ValueTask Focus(string window, CancellationToken cancellation = default)
        => throw Unsupported("ControlWindows");

    /// <inheritdoc />
    public ValueTask Close(string window, CancellationToken cancellation = default)
        => throw Unsupported("ControlWindows");

    /// <inheritdoc />
    public ValueTask Minimize(string window, CancellationToken cancellation = default)
        => throw Unsupported("ControlWindows");

    /// <inheritdoc />
    public ValueTask Maximize(string window, CancellationToken cancellation = default)
        => throw Unsupported("ControlWindows");

    /// <inheritdoc />
    public ValueTask Restore(string window, CancellationToken cancellation = default)
        => throw Unsupported("ControlWindows");

    /// <inheritdoc />
    public ValueTask Move(string window, int x, int y, int? width, int? height, CancellationToken cancellation = default)
        => throw Unsupported("ControlWindows");

    /// <inheritdoc />
    public ValueTask SendKey(string key, IReadOnlyList<string> modifiers, CancellationToken cancellation = default)
        => throw Unsupported("SendInput");

    /// <inheritdoc />
    public ValueTask TypeText(string text, CancellationToken cancellation = default)
        => throw Unsupported("SendInput");

    /// <inheritdoc />
    public ValueTask MovePointer(int x, int y, CancellationToken cancellation = default)
        => throw Unsupported("SendInput");

    /// <inheritdoc />
    public ValueTask ClickPointer(string button, int count, CancellationToken cancellation = default)
        => throw Unsupported("SendInput");

    /// <inheritdoc />
    public ValueTask ScrollPointer(int deltaX, int deltaY, CancellationToken cancellation = default)
        => throw Unsupported("SendInput");

    /// <inheritdoc />
    public ValueTask<DesktopPoint> PointerPosition(CancellationToken cancellation = default)
        => throw Unsupported("SendInput");

    /// <inheritdoc />
    public ValueTask<string> Screenshot(DesktopCaptureRequest request, CancellationToken cancellation = default)
        => throw Unsupported("CaptureScreen");

    /// <inheritdoc />
    public ValueTask<IAsyncDisposable> RegisterHotkey(string key, IReadOnlyList<string> modifiers, Func<ValueTask> pressed, CancellationToken cancellation = default)
        => throw Unsupported("GlobalHotkeys");
}
