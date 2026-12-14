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

    /// <inheritdoc />
    public async Task Look(IReadOnlyList<PendingQuestion> questions, CancellationToken cancellation = default)
    {
        bool added = false;
        lock (known)
        {
            foreach (PendingQuestion question in questions)
            {
                added |= known.Add((question.Id, question.Asked));
            }
        }

        if (!added || !File.Exists(settings))
        {
            return;
        }

        if (Uri.TryCreate((await File.ReadAllTextAsync(settings, cancellation)).Trim(), UriKind.Absolute, out Uri? address) && address.Scheme is "http" or "https")
        {
            using HttpResponseMessage response = await client.PostAsync(address, new StringContent("The agent on your computer asks something."), cancellation);
        }
    }
}
