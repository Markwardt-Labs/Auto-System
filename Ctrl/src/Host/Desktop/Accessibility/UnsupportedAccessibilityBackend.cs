namespace Markwardt.ControlScript;

/// <summary>
/// The accessibility backend of a session without a usable accessibility bus: every function throws <c>UnsupportedError('Accessibility')</c>.
/// </summary>
/// <param name="reason">Why accessibility is not available.</param>
internal sealed class UnsupportedAccessibilityBackend(string reason) : IAccessibilityBackend
{
    /// <inheritdoc />
    public string? Reason => reason;

    private ScriptException Unsupported()
        => ScriptException.UnsupportedError($"The Accessibility capability is not available: {reason}", MapValue.Of([new("Capability", "Accessibility")]));

    /// <inheritdoc />
    public ValueTask<bool> Probe(CancellationToken cancellation = default)
        => ValueTask.FromResult(false);

    /// <inheritdoc />
    public ValueTask<IReadOnlyList<string>> Applications(CancellationToken cancellation = default)
        => throw Unsupported();

    /// <inheritdoc />
    public ValueTask<IReadOnlyList<AccessibleInfo>> Find(AccessibleQuery query, CancellationToken cancellation = default)
        => throw Unsupported();

    /// <inheritdoc />
    public ValueTask<IReadOnlyList<AccessibleInfo>> Children(AccessibleRef element, CancellationToken cancellation = default)
        => throw Unsupported();

    /// <inheritdoc />
    public ValueTask<AccessibleInfo?> Parent(AccessibleRef element, CancellationToken cancellation = default)
        => throw Unsupported();

    /// <inheritdoc />
    public ValueTask<string> Text(AccessibleRef element, CancellationToken cancellation = default)
        => throw Unsupported();

    /// <inheritdoc />
    public ValueTask<double?> Value(AccessibleRef element, CancellationToken cancellation = default)
        => throw Unsupported();

    /// <inheritdoc />
    public ValueTask Click(AccessibleRef element, CancellationToken cancellation = default)
        => throw Unsupported();

    /// <inheritdoc />
    public ValueTask Toggle(AccessibleRef element, CancellationToken cancellation = default)
        => throw Unsupported();

    /// <inheritdoc />
    public ValueTask Select(AccessibleRef element, CancellationToken cancellation = default)
        => throw Unsupported();

    /// <inheritdoc />
    public ValueTask Focus(AccessibleRef element, CancellationToken cancellation = default)
        => throw Unsupported();

    /// <inheritdoc />
    public ValueTask SetText(AccessibleRef element, string text, CancellationToken cancellation = default)
        => throw Unsupported();
}
