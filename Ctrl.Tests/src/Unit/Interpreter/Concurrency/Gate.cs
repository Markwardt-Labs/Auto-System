namespace Markwardt.ControlScript.Tests;

internal sealed class Gate
{
    private readonly object gate = new();
    private readonly List<ContextCompletion<bool>> waiters = [];
    private bool isOpen;

    public Task Wait()
    {
        lock (gate)
        {
            if (isOpen)
            {
                return Task.CompletedTask;
            }

            ContextCompletion<bool> waiter = new();
            waiters.Add(waiter);
            return waiter.Completion;
        }
    }

    public void Open()
    {
        ContextCompletion<bool>[] toWake;
        lock (gate)
        {
            isOpen = true;
            toWake = [.. waiters];
            waiters.Clear();
        }

        foreach (ContextCompletion<bool> waiter in toWake)
        {
            waiter.SetResult(true);
        }
    }
}
