namespace Markwardt.ControlScript;

/// <summary>
/// A value with reference semantics that can change after creation; the interpreter listens to <see cref="Changed"/> to notify reactive state.
/// </summary>
internal abstract class MutableValue : ScriptValue
{
    /// <summary>
    /// Raised after every mutation of the value itself (not of values nested in it).
    /// </summary>
    public event Action<MutableValue>? Changed;

    /// <inheritdoc />
    internal override bool IsContainer => true;

    /// <summary>
    /// Raises <see cref="Changed"/>.
    /// </summary>
    public void NotifyChanged()
        => Changed?.Invoke(this);
}
