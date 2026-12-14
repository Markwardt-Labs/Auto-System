namespace Markwardt.AutoSystem.Remote;

/// <summary>Tells a phone that the agent waits for an answer, through a push address the user chose. The question itself is not sent.</summary>
internal interface IQuestionNotifier
{
    /// <summary>Takes the questions that wait now and sends a notification when one is new.</summary>
    /// <param name="questions">The pending questions.</param>
    /// <param name="cancellation">Cancels the notification.</param>
    Task Look(IReadOnlyList<PendingQuestion> questions, CancellationToken cancellation = default);
}

/// <inheritdoc />
/// <param name="settings">The file that holds the address, one line.</param>
/// <param name="client">Sends the notification.</param>
internal sealed class QuestionNotifier(string settings, HttpClient client) : IQuestionNotifier
{
    private readonly HashSet<(int, DateTimeOffset)> known = [];
    private readonly SemaphoreSlim gate = new(1, 1);

    /// <inheritdoc />
    public async Task Look(IReadOnlyList<PendingQuestion> questions, CancellationToken cancellation = default)
    {
        await gate.WaitAsync(cancellation);
        try
        {
            (int, DateTimeOffset)[] added = [.. questions.Select(question => (question.Id, question.Asked)).Where(question => !known.Contains(question))];
            if (added.Length == 0)
            {
                return;
            }

            if (File.Exists(settings) && Uri.TryCreate((await File.ReadAllTextAsync(settings, cancellation)).Trim(), UriKind.Absolute, out Uri? address) && address.Scheme is "http" or "https")
            {
                using HttpResponseMessage response = await client.PostAsync(address, new StringContent("The agent on your computer asks something."), cancellation);
                response.EnsureSuccessStatusCode();
            }

            // Only now, so that a notification that could not be sent is tried again.
            known.UnionWith(added);
        }
        finally
        {
            gate.Release();
        }
    }
}
