namespace Markwardt.ControlScript.Tests;

internal sealed class FakeObservable<TItem> : IObservable<TItem>
{
    private readonly List<IObserver<TItem>> observers = [];

    public int Subscribers => observers.Count;

    public IDisposable Subscribe(IObserver<TItem> observer)
    {
        observers.Add(observer);
        return new ActionDisposable(() => observers.Remove(observer));
    }

    public void Publish(TItem item)
    {
        foreach (IObserver<TItem> observer in observers.ToArray())
        {
            observer.OnNext(item);
        }
    }
}
