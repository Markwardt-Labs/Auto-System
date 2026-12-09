namespace Markwardt.AutoSystem;

/// <summary>The questions the agent is waiting for the user to answer.</summary>
public interface IQuestionQueue
{
    /// <summary>Raised when a question was added or answered.</summary>
    event Action? Changed;

    /// <summary>Gets the questions waiting for an answer, oldest first.</summary>
    IReadOnlyList<PendingQuestion> Pending { get; }

    /// <summary>Adds a question and waits for the user's answer.</summary>
    /// <param name="question">The question.</param>
    /// <param name="cancellation">Withdraws the question.</param>
    Task<string> Ask(string question, CancellationToken cancellation = default);

    /// <summary>Answers a pending question.</summary>
    /// <param name="id">The question's identifier.</param>
    /// <param name="answer">The answer.</param>
    bool Answer(int id, string answer);

    /// <summary>Withdraws every pending question.</summary>
    void CancelAll();
}

/// <inheritdoc />
public sealed class QuestionQueue : IQuestionQueue
{
    private readonly Lock gate = new();
    private readonly SortedDictionary<int, (PendingQuestion Question, TaskCompletionSource<string> Completion)> waiting = [];
    private int nextId;

    /// <inheritdoc />
    public event Action? Changed;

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
    public async Task<string> Ask(string question, CancellationToken cancellation = default)
    {
        TaskCompletionSource<string> completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
        PendingQuestion pending;
        lock (gate)
        {
            pending = new PendingQuestion(++nextId, question, DateTimeOffset.UtcNow);
            waiting[pending.Id] = (pending, completion);
        }

        Changed?.Invoke();
        using CancellationTokenRegistration registration = cancellation.Register(() => completion.TrySetCanceled(cancellation));
        try
        {
            return await completion.Task;
        }
        finally
        {
            lock (gate)
            {
                waiting.Remove(pending.Id);
            }

            Changed?.Invoke();
        }
    }

    /// <inheritdoc />
    public bool Answer(int id, string answer)
    {
        TaskCompletionSource<string>? completion;
        lock (gate)
        {
            completion = waiting.TryGetValue(id, out (PendingQuestion Question, TaskCompletionSource<string> Completion) entry) ? entry.Completion : null;
        }

        return completion?.TrySetResult(answer) == true;
    }

    /// <inheritdoc />
    public void CancelAll()
    {
        List<TaskCompletionSource<string>> all;
        lock (gate)
        {
            all = [.. waiting.Values.Select(entry => entry.Completion)];
        }

        foreach (TaskCompletionSource<string> completion in all)
        {
            completion.TrySetCanceled();
        }
    }
}
