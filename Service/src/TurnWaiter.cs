namespace Markwardt.AutoSystem.Service;

/// <summary>How a turn that was waited for ended.</summary>
internal sealed record TurnOutcome
{
    /// <summary>Gets a value indicating whether the agent's work failed or the connection to it was lost.</summary>
    public required bool Failed { get; init; }

    /// <summary>Gets the replies and failures, in order.</summary>
    public required string Reply { get; init; }

    /// <summary>Gets a value indicating whether the agent asked the user something.</summary>
    public bool Asked { get; init; }
}

/// <summary>Sends a message and follows the work until the agent is done.</summary>
internal interface ITurnWaiter
{
    /// <summary>Sends and waits.</summary>
    /// <param name="session">The session identifier.</param>
    /// <param name="text">The message.</param>
    /// <param name="happened">Receives what happens in the session.</param>
    /// <param name="asked">Receives the questions of the session while it waits.</param>
    /// <param name="cancellation">Stops waiting; the agent goes on.</param>
    Task<TurnOutcome> Send(string session, string text, Action<AgentEvent>? happened = null, Action<PendingQuestion>? asked = null, CancellationToken cancellation = default);
}

/// <inheritdoc />
internal sealed class TurnWaiter(IAgentService service) : ITurnWaiter
{
    /// <inheritdoc />
    public async Task<TurnOutcome> Send(string session, string text, Action<AgentEvent>? happened = null, Action<PendingQuestion>? asked = null, CancellationToken cancellation = default)
    {
        TaskCompletionSource ended = new(TaskCreationOptions.RunContinuationsAsynchronously);
        StringBuilder reply = new();
        bool failed = false;
        bool questioned = false;
        Action<AgentEvent> follow = entry =>
        {
            if (entry.Kind == "reconnected")
            {
                failed = true;
                reply.AppendLine("The agent service was restarted; follow the work with auto-agent watch.");
                ended.TrySetResult();
            }

            if (entry.Session != session || entry.Kind == "input")
            {
                return;
            }

            happened?.Invoke(entry);
            if (entry.Kind is "message" or "failure")
            {
                reply.AppendLine(entry.Text);
            }

            failed |= entry.Kind == "failure";
            if (entry is { Kind: "state", Working: false })
            {
                ended.TrySetResult();
            }
        };
        Action<IReadOnlyList<PendingQuestion>> asks = pending =>
        {
            foreach (PendingQuestion question in pending.Where(question => question.Session == session))
            {
                questioned = true;
                asked?.Invoke(question);
            }
        };
        service.Activity += follow;
        service.QuestionsChanged += asks;
        try
        {
            await service.Send(session, text, cancellation: cancellation);
            await ended.Task.WaitAsync(cancellation);
            return new() { Failed = failed, Reply = reply.ToString().Trim(), Asked = questioned };
        }
        finally
        {
            service.Activity -= follow;
            service.QuestionsChanged -= asks;
        }
    }
}
