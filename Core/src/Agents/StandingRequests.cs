namespace Markwardt.AutoSystem;

/// <summary>The standing requests of the machine. The agent service runs them; anything may add and remove them.</summary>
public interface IStandingRequests
{
    /// <summary>Lists them in the order they were added.</summary>
    /// <param name="cancellation">Cancels the call.</param>
    Task<IReadOnlyList<StandingRequest>> List(CancellationToken cancellation = default);

    /// <summary>Adds one.</summary>
    /// <param name="request">What the agent is asked.</param>
    /// <param name="trigger">What makes it run, in one of the forms of <see cref="Trigger.Forms" />.</param>
    /// <param name="cancellation">Cancels the call.</param>
    /// <exception cref="ArgumentException">The request is empty or the trigger is wrong.</exception>
    Task<StandingRequest> Add(string request, string trigger, CancellationToken cancellation = default);

    /// <summary>Removes one.</summary>
    /// <param name="id">Its number.</param>
    /// <param name="cancellation">Cancels the call.</param>
    /// <returns>Whether there was such a request.</returns>
    Task<bool> Remove(int id, CancellationToken cancellation = default);

    /// <summary>Changes one.</summary>
    /// <param name="id">Its number.</param>
    /// <param name="change">Gives the changed request.</param>
    /// <param name="cancellation">Cancels the call.</param>
    /// <returns>Whether there was such a request.</returns>
    Task<bool> Change(int id, Func<StandingRequest, StandingRequest> change, CancellationToken cancellation = default);
}

/// <inheritdoc />
public sealed class StandingRequests(AutoSystemPaths paths, TimeProvider clock) : IStandingRequests
{
    private readonly JsonFileStore<StandingData> store = new(paths.Standing);

    /// <inheritdoc />
    public async Task<IReadOnlyList<StandingRequest>> List(CancellationToken cancellation = default)
        => (await store.Load(cancellation)).Requests;

    /// <inheritdoc />
    public async Task<StandingRequest> Add(string request, string trigger, CancellationToken cancellation = default)
    {
        if (string.IsNullOrWhiteSpace(request))
        {
            throw new ArgumentException("A standing request needs something to ask for.");
        }

        Trigger.Parse(trigger);
        StandingRequest? added = null;
        await store.Update(
            data =>
            {
                added = new() { Id = ++data.Next, Request = request.Trim(), Trigger = trigger.Trim(), Added = clock.GetUtcNow() };
                data.Requests.Add(added);
                return true;
            },
            cancellation);
        return added!;
    }

    /// <inheritdoc />
    public Task<bool> Remove(int id, CancellationToken cancellation = default)
        => store.Update(data => data.Requests.RemoveAll(request => request.Id == id) > 0, cancellation);

    /// <inheritdoc />
    public Task<bool> Change(int id, Func<StandingRequest, StandingRequest> change, CancellationToken cancellation = default)
        => store.Update(
            data =>
            {
                int index = data.Requests.FindIndex(request => request.Id == id);
                if (index < 0)
                {
                    return false;
                }

                data.Requests[index] = change(data.Requests[index]);
                return true;
            },
            cancellation);
}
