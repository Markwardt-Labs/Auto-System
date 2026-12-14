namespace Markwardt.AutoSystem.Rescue;

/// <summary>One of the conversations of the shell, which the agent service runs and keeps.</summary>
internal interface IServiceConversation : IRescueConversation
{
    /// <summary>Shows the newest of what was said.</summary>
    /// <param name="cancellation">Cancels the call.</param>
    Task Recall(CancellationToken cancellation = default);

    /// <summary>Shows what the agent does until it is done.</summary>
    /// <param name="cancellation">Stops watching; the agent goes on.</param>
    Task Follow(CancellationToken cancellation = default);
}

/// <inheritdoc />
internal sealed class ServiceConversation(IRescueConsole console, IAgentService service, string session) : IServiceConversation
{
    private readonly int recalled = 12;
    private readonly HashSet<int> asked = [];
    private bool streamed;

    /// <inheritdoc />
    public bool Broken => false;

    /// <inheritdoc />
    public async Task Recall(CancellationToken cancellation = default)
    {
        foreach (AgentEvent entry in await service.History(session, recalled, cancellation))
        {
            if (entry.Kind == "input")
            {
                console.WriteLine("> " + (entry.Text ?? "").OneLine(160));
            }
            else
            {
                Show(entry);
            }

            EndLine();
        }
    }

    /// <inheritdoc />
    public Task Say(string text, IReadOnlyList<string> notes, CancellationToken cancellation = default)
        => Watch(() => service.Send(session, text, notes.Count == 0 ? null : string.Join("\n\n", notes), cancellation: cancellation), cancellation);

    /// <inheritdoc />
    public Task Follow(CancellationToken cancellation = default)
        => Watch(() => Task.CompletedTask, cancellation);

    // The conversation belongs to the service and stays as it is.
    /// <inheritdoc />
    public ValueTask DisposeAsync()
        => ValueTask.CompletedTask;

    private async Task Watch(Func<Task> start, CancellationToken cancellation = default)
    {
        Channel<AgentEvent> events = Channel.CreateUnbounded<AgentEvent>();
        Action<AgentEvent> follow = entry =>
        {
            if (entry.Session == session || entry.Kind == "reconnected")
            {
                events.Writer.TryWrite(entry);
            }
        };
        service.Activity += follow;
        try
        {
            streamed = false;
            console.WriteLine("(Working. Esc stops it.)");
            await start();
            long started = Stopwatch.GetTimestamp();
            bool finished = false;
            while (true)
            {
                if (await console.Interrupted(cancellation))
                {
                    console.WriteLine("(Stopping.)");
                    await service.Interrupt(session, cancellation);
                }

                await Ask(cancellation);
                while (events.Reader.TryRead(out AgentEvent? entry))
                {
                    if (entry.Kind == "reconnected")
                    {
                        EndLine();
                        console.WriteLine("The agent service was restarted. Open the conversation again with /chats.");
                        return;
                    }

                    Show(entry);
                    finished |= entry is { Kind: "state", Working: false };
                }

                if (!service.IsWorking(session) && events.Reader.Count == 0 && (finished || Stopwatch.GetElapsedTime(started) > TimeSpan.FromSeconds(3)))
                {
                    EndLine();
                    return;
                }

                await Task.Delay(30, cancellation);
            }
        }
        finally
        {
            service.Activity -= follow;
        }
    }

    private async Task Ask(CancellationToken cancellation = default)
    {
        foreach (PendingQuestion question in await service.Questions(cancellation))
        {
            if (question.Session == session && asked.Add(question.Id))
            {
                EndLine();
                console.WriteLine("The agent asks: " + question.Text.ForScreen);
                string? answer = await console.ReadLine("Your answer: ", false, cancellation);
                await service.Answer(question.Id, answer ?? "The user did not answer.", cancellation);
            }
        }
    }

    private void EndLine()
    {
        if (streamed)
        {
            console.WriteLine();
            streamed = false;
        }
    }

    private void Show(AgentEvent entry)
    {
        switch (entry.Kind)
        {
            case "delta":
                streamed = true;
                console.Write((entry.Text ?? "").ForScreen);
                break;
            case "message":
                if (!streamed)
                {
                    console.Write((entry.Text ?? "").ForScreen);
                    streamed = true;
                }

                EndLine();
                break;
            case "toolCall":
                EndLine();
                console.WriteLine("  " + (entry.Text ?? "").OneLine(160));
                break;
            case "toolResult" when entry.IsError:
                EndLine();
                console.WriteLine("  (failed) " + (entry.Output ?? "").OneLine(160));
                break;
            case "failure":
                EndLine();
                console.WriteLine("The agent failed: " + (entry.Text ?? "").OneLine(600));
                break;
            case "interrupted":
                EndLine();
                console.WriteLine("(Stopped.)");
                break;
        }
    }
}
