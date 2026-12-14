namespace Markwardt.AutoSystem.Remote;

/// <summary>Looks at the pending questions again and again, so that a notification that could not be sent is tried once more.</summary>
internal interface IQuestionWatch
{
    /// <summary>Watches until cancelled; a failure is reported and does not end it.</summary>
    /// <param name="cancellation">Ends the watch.</param>
    Task Watch(CancellationToken cancellation = default);
}

/// <inheritdoc />
/// <param name="agents">Has the questions. Asking once connects to the service, so that its events arrive without a phone having asked for anything.</param>
/// <param name="notifier">Is told them.</param>
/// <param name="pause">The time between two looks.</param>
internal sealed class QuestionWatch(IAgentService agents, IQuestionNotifier notifier, TimeSpan pause) : IQuestionWatch
{
    /// <inheritdoc />
    public async Task Watch(CancellationToken cancellation = default)
    {
        while (!cancellation.IsCancellationRequested)
        {
            try
            {
                await notifier.Look(await agents.Questions(cancellation), cancellation);
            }
            catch (Exception exception) when (exception is IOException or SocketException or AgentServiceException or HttpRequestException
                || (exception is OperationCanceledException && !cancellation.IsCancellationRequested))
            {
                // A request that timed out is also reported as cancelled.
                Console.Error.WriteLine("The questions could not be looked at: " + exception.Message);
            }
            catch (OperationCanceledException)
            {
                return;
            }

            await Task.Delay(pause, cancellation).ContinueWith(_ => { }, TaskScheduler.Default);
        }
    }
}
