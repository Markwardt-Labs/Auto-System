namespace Markwardt.AutoSystem.Rescue;

/// <summary>One conversation with one agent, which is forgotten when it ends.</summary>
internal interface IRescueConversation : IAsyncDisposable
{
    /// <summary>Gets a value indicating whether the agent had to be stopped by force, so that the conversation cannot go on.</summary>
    bool Broken { get; }

    /// <summary>Says something and shows what the agent does until it is done.</summary>
    /// <param name="text">What the user typed.</param>
    /// <param name="notes">What the agent is told along with it.</param>
    /// <param name="cancellation">Cancels the turn.</param>
    Task Say(string text, IReadOnlyList<string> notes, CancellationToken cancellation = default);
}

/// <inheritdoc />
internal sealed class RescueConversation : IRescueConversation
{
    /// <summary>Takes over a session.</summary>
    /// <param name="console">Where it is shown.</param>
    /// <param name="tool">The provider of the session, which deletes it at the end.</param>
    /// <param name="session">The session.</param>
    public RescueConversation(IRescueConsole console, IPromptProvider tool, IPromptSession session)
    {
        this.console = console;
        this.tool = tool;
        this.session = session;
        IPromptSessionConfiguration configuration = session.Configuration;
        configuration.Instructions = RescueManual.Text;
        configuration.EnableShell = true;
        configuration.Workspace = IStore.FromDisk("/", sandbox: false);
        configuration.IsPersistent = true;
        configuration.Asker = Ask;
        subscription = session.Output.Subscribe(new Watcher(item => items.Writer.TryWrite(item)));
    }

    private readonly IRescueConsole console;
    private readonly IPromptProvider tool;
    private readonly IPromptSession session;
    private readonly IDisposable subscription;
    private readonly Channel<object> items = Channel.CreateUnbounded<object>();
    private bool streamed;
    private bool finished;

    /// <inheritdoc />
    public bool Broken { get; private set; }

    /// <inheritdoc />
    public async Task Say(string text, IReadOnlyList<string> notes, CancellationToken cancellation = default)
    {
        while (items.Reader.TryRead(out _))
        {
        }

        finished = false;
        streamed = false;
        console.WriteLine("(Working. Esc stops it.)");
        await session.Send(text, new PromptOptions { Notes = [.. notes] }, cancellation);
        long started = Stopwatch.GetTimestamp();
        bool interrupted = false;
        while (true)
        {
            if (await console.Interrupted(cancellation))
            {
                if (interrupted)
                {
                    // The agent did not stop when asked, so its process is ended.
                    session.Dispose();
                    Broken = true;
                    console.WriteLine("The agent was stopped. The next message starts a new conversation.");
                    return;
                }

                interrupted = true;
                console.WriteLine("(Stopping. Press Esc again to force it.)");
                await session.Interrupt(cancellation);
            }

            while (items.Reader.TryRead(out object? item))
            {
                await Show(item, cancellation);
            }

            if (session.State == PromptSessionState.Waiting && items.Reader.Count == 0 && (finished || Stopwatch.GetElapsedTime(started) > TimeSpan.FromSeconds(3)))
            {
                EndLine();
                return;
            }

            await Task.Delay(30, cancellation);
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        subscription.Dispose();
        session.Dispose();
        try
        {
            using CancellationTokenSource limit = new(TimeSpan.FromSeconds(10));
            await tool.Delete(session.Id, limit.Token);
        }
        catch (Exception exception) when (exception is PromptSessionException or IOException or OperationCanceledException)
        {
        }
    }

    private async Task<string> Ask(string question, CancellationToken cancellation)
    {
        TaskCompletionSource<string> answer = new(TaskCreationOptions.RunContinuationsAsynchronously);
        items.Writer.TryWrite(new AgentQuestion(question, answer));
        return await answer.Task.WaitAsync(cancellation);
    }

    private void EndLine()
    {
        if (streamed)
        {
            console.WriteLine();
            streamed = false;
        }
    }

    private async Task Show(object item, CancellationToken cancellation = default)
    {
        switch (item)
        {
            case AgentQuestion question:
                EndLine();
                console.WriteLine("The agent asks: " + question.Text.ForScreen);
                question.Answer.TrySetResult(await console.ReadLine("Your answer: ", false, cancellation) ?? "The user did not answer.");
                break;
            case PromptDeltaEvent delta:
                streamed = true;
                console.Write(delta.Text.ForScreen);
                break;
            case PromptMessageEvent message:
                if (!streamed)
                {
                    console.Write(message.Text.ForScreen);
                    streamed = true;
                }

                EndLine();
                break;
            case PromptToolCallEvent call:
                EndLine();
                console.WriteLine("  " + PromptEventText.Describe(call).OneLine(160));
                break;
            case PromptToolResultEvent { IsError: true } result:
                EndLine();
                console.WriteLine("  (failed) " + result.Output.OneLine(160));
                break;
            case PromptFailureEvent failure:
                EndLine();
                console.WriteLine("The agent failed: " + failure.Message.OneLine(600));
                break;
            case PromptInterruptedEvent:
                EndLine();
                console.WriteLine("(Stopped.)");
                break;
            case PromptStateEvent { State: PromptSessionState.Waiting }:
                finished = true;
                break;
        }
    }

    private sealed class Watcher(Action<PromptEvent> next) : IObserver<PromptEvent>
    {
        public void OnCompleted()
        {
        }

        public void OnError(Exception error)
        {
        }

        public void OnNext(PromptEvent value)
            => next(value);
    }
}
