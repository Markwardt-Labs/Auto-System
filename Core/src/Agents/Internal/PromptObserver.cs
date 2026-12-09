namespace Markwardt.AutoSystem;

/// <summary>An observer that calls an action.</summary>
/// <typeparam name="T">The kind of value observed.</typeparam>
/// <param name="onNext">Called with each value.</param>
internal sealed class PromptObserver<T>(Action<T> onNext) : IObserver<T>
{
    /// <inheritdoc />
    public void OnCompleted()
    {
    }

    /// <inheritdoc />
    public void OnError(Exception error)
    {
    }

    /// <inheritdoc />
    public void OnNext(T value)
        => onNext(value);
}
