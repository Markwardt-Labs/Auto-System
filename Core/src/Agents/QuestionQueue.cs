namespace Markwardt.AutoSystem;

/// <summary>The questions agents are waiting for the user to answer.</summary>
public interface IQuestionQueue : IQuestionAsker
{
    /// <summary>Raised when a question was added or removed.</summary>
    event Action? Changed;

    /// <summary>Raised when a question was answered whose asker is gone, because the program that held it was restarted.</summary>
    event Action<PendingQuestion, string>? AnsweredLater;

    /// <summary>Gets the questions waiting for an answer, oldest first.</summary>
    IReadOnlyList<PendingQuestion> Pending { get; }

    /// <summary>Takes over the saved questions of sessions, which the program that asked them left unanswered. Saved questions without a session are dropped, since whoever asked them asks again.</summary>
    /// <param name="cancellation">Cancels the load.</param>
    Task Load(CancellationToken cancellation = default);

    /// <summary>Answers a pending question.</summary>
    /// <param name="id">The question's identifier.</param>
    /// <param name="answer">The answer.</param>
    /// <param name="cancellation">Cancels the call.</param>
    /// <returns>Whether there was such a question.</returns>
    Task<bool> Answer(int id, string answer, CancellationToken cancellation = default);

    /// <summary>Removes the questions of a session that is deleted or stopped and have no asker any more.</summary>
    /// <param name="session">The session identifier.</param>
    /// <param name="cancellation">Cancels the call.</param>
    Task Withdraw(string session, CancellationToken cancellation = default);

    /// <summary>Withdraws every pending question.</summary>
    void CancelAll();

    /// <summary>Keeps the pending questions saved from now on, for a program that is about to end.</summary>
    void Retain();
}

/// <inheritdoc />
/// <param name="path">The file the questions are saved to, or null to keep them in memory only.</param>
public sealed class QuestionQueue(string? path = null) : IQuestionQueue
{
    private readonly Lock gate = new();
    private readonly SortedDictionary<int, (PendingQuestion Question, TaskCompletionSource<string>? Completion)> waiting = [];
    private readonly JsonFileStore<QuestionData>? store = path is null ? null : new(path);
    private readonly SemaphoreSlim saving = new(1, 1);
    private int nextId;
    private bool retained;

    /// <inheritdoc />
    public event Action? Changed;

    /// <inheritdoc />
    public event Action<PendingQuestion, string>? AnsweredLater;

    /// <inheritdoc />
    public IReadOnlyList<PendingQuestion> Pending
    {
        get
        {
            lock (gate)
            {
                return [.. waiting.Values.Select(entry => entry.Question)];
            }
        }
    }

    /// <inheritdoc />
    public async Task Load(CancellationToken cancellation = default)
    {
        if (store is null)
        {
            return;
        }

        QuestionData data = await store.Load(cancellation);
        lock (gate)
        {
            nextId = Math.Max(nextId, data.Next);
            foreach (PendingQuestion question in data.Questions.Where(question => question.Session is not null))
            {
                waiting.TryAdd(question.Id, (question, null));
            }
        }

        await Save(cancellation);
        Changed?.Invoke();
    }

    /// <inheritdoc />
    public async Task<string> Ask(string question, string? session = null, CancellationToken cancellation = default)
    {
        TaskCompletionSource<string> completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
        PendingQuestion pending;
        lock (gate)
        {
            pending = new PendingQuestion(++nextId, question, DateTimeOffset.UtcNow, session);
            waiting[pending.Id] = (pending, completion);
        }

        try
        {
            await Save(cancellation);
            Changed?.Invoke();
            using CancellationTokenRegistration registration = cancellation.Register(() => completion.TrySetCanceled(cancellation));
            return await completion.Task;
        }
        finally
        {
            if (!retained)
            {
                await Remove(pending.Id);
            }
        }
    }

    /// <inheritdoc />
    public async Task<bool> Answer(int id, string answer, CancellationToken cancellation = default)
    {
        (PendingQuestion Question, TaskCompletionSource<string>? Completion) entry;
        lock (gate)
        {
            if (!waiting.TryGetValue(id, out entry))
            {
                return false;
            }
        }

        if (entry.Completion is TaskCompletionSource<string> completion)
        {
            return completion.TrySetResult(answer);
        }

        if (!await Remove(id, cancellation))
        {
            return false;
        }

        AnsweredLater?.Invoke(entry.Question, answer);
        return true;
    }

    /// <inheritdoc />
    public async Task Withdraw(string session, CancellationToken cancellation = default)
    {
        List<int> ids;
        lock (gate)
        {
            ids = [.. waiting.Values.Where(entry => entry.Completion is null && entry.Question.Session == session).Select(entry => entry.Question.Id)];
        }

        foreach (int id in ids)
        {
            await Remove(id, cancellation);
        }
    }

    /// <inheritdoc />
    public void CancelAll()
    {
        List<TaskCompletionSource<string>> all;
        lock (gate)
        {
            all = [.. waiting.Values.Select(entry => entry.Completion).OfType<TaskCompletionSource<string>>()];
        }

        foreach (TaskCompletionSource<string> completion in all)
        {
            completion.TrySetCanceled();
        }
    }

    /// <inheritdoc />
    public void Retain()
        => retained = true;

    private async Task<bool> Remove(int id, CancellationToken cancellation = default)
    {
        bool removed;
        lock (gate)
        {
            removed = waiting.Remove(id);
        }

        if (removed)
        {
            await Save(cancellation);
            Changed?.Invoke();
        }

        return removed;
    }

    // The snapshot is taken inside the lock of the writes, so that an older one never replaces a newer one.
    private async Task Save(CancellationToken cancellation = default)
    {
        if (store is null)
        {
            return;
        }

        await saving.WaitAsync(cancellation);
        try
        {
            QuestionData data;
            lock (gate)
            {
                data = new() { Next = nextId, Questions = [.. waiting.Values.Select(entry => entry.Question)] };
            }

            await store.Save(data, cancellation);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // A question still reaches the user when it cannot be saved.
        }
        finally
        {
            saving.Release();
        }
    }
}
