namespace Markwardt.AutoSystem.Service;

/// <summary>The commands of <c>auto-agent</c>, which work with the running service.</summary>
internal interface IAgentCommandLine
{
    /// <summary>Runs one command and returns the exit code.</summary>
    /// <param name="arguments">The command and its arguments.</param>
    /// <param name="cancellation">Ends a command that waits.</param>
    Task<int> Run(IReadOnlyList<string> arguments, CancellationToken cancellation = default);
}

/// <inheritdoc />
internal sealed class AgentCommandLine(IAgentService service, IQuestionAsker asker, TextWriter output, TextWriter error) : IAgentCommandLine
{
    private string Usage => """
        Auto System agent service: the sessions of the agents, without the shell.
          auto-agent list                      the sessions, newest first
          auto-agent new [--wait] <request>    start a session with a request and print its identifier
          auto-agent send [--wait] <id> <text> say something in a session
          auto-agent show <id>                 the conversation of a session
          auto-agent watch [<id>]              follow what the agents do
          auto-agent stop <id>                 interrupt the agent of a session
          auto-agent done <id>                 mark a session completed
          auto-agent delete <id>               delete a session
          auto-agent questions                 the questions that wait for an answer
          auto-agent answer <number> <text>    answer one
          auto-agent ask <question>            ask the user and print what they answer
          auto-agent serve                     run the service (systemd does this)
        --wait prints the replies and returns when the agent is done.
        """;

    /// <inheritdoc />
    public async Task<int> Run(IReadOnlyList<string> arguments, CancellationToken cancellation = default)
    {
        bool wait = arguments.Count > 1 && arguments[1] == "--wait";
        string[] rest = [.. arguments.Skip(wait ? 2 : 1)];
        string command = arguments.Count > 0 ? arguments[0] : "--help";
        try
        {
            switch (command)
            {
                case "list" when rest.Length == 0:
                    await List(cancellation);
                    return 0;
                case "new" when rest.Length > 0:
                    string created = await service.Create(cancellation: cancellation);
                    string request = string.Join(' ', rest);
                    await service.Rename(created, request.Length > 36 ? request[..36] + "..." : request, cancellation);
                    output.WriteLine(created);
                    return await Say(created, request, wait, cancellation);
                case "send" when rest.Length > 1:
                    return await Say(rest[0], string.Join(' ', rest[1..]), wait, cancellation);
                case "show" when rest.Length == 1:
                    foreach (AgentEvent entry in await service.History(rest[0], 200, cancellation))
                    {
                        Print(entry);
                    }

                    return 0;
                case "watch" when rest.Length <= 1:
                    return await Watch(rest.FirstOrDefault(), cancellation);
                case "stop" when rest.Length == 1:
                    await service.Interrupt(rest[0], cancellation);
                    return 0;
                case "done" when rest.Length == 1:
                    await service.Complete(rest[0], cancellation);
                    return 0;
                case "delete" when rest.Length == 1:
                    await service.Delete(rest[0], cancellation);
                    return 0;
                case "questions" when rest.Length == 0:
                    foreach (PendingQuestion question in await service.Questions(cancellation))
                    {
                        output.WriteLine($"{question.Id}. {question.Text}");
                    }

                    return 0;
                case "answer" when rest.Length > 1 && int.TryParse(rest[0], out int number):
                    if (await service.Answer(number, string.Join(' ', rest[1..]), cancellation))
                    {
                        return 0;
                    }

                    error.WriteLine($"There is no question {number}.");
                    return 1;
                case "ask" when rest.Length > 0:
                    output.WriteLine(await asker.Ask(string.Join(' ', rest), cancellation: cancellation));
                    return 0;
                default:
                    output.WriteLine(Usage);
                    return command is "--help" or "-h" ? 0 : 2;
            }
        }
        catch (AgentServiceException exception)
        {
            error.WriteLine(exception.Message);
            return 1;
        }
        catch (OperationCanceledException)
        {
            return 130;
        }
    }

    private async Task List(CancellationToken cancellation = default)
    {
        foreach (SessionSummary session in await service.List(cancellation))
        {
            string state = session.Working ? "working" : session.CompletedAt is null ? "open" : "done";
            output.WriteLine($"{session.Id}  {state,-7}  {session.Name}");
        }
    }

    private void Print(AgentEvent entry)
    {
        string? line = entry.Kind switch
        {
            "input" => "> " + entry.Text,
            "message" => entry.Text,
            "toolCall" => "  " + entry.Text,
            "failure" => "Failed: " + entry.Text,
            "interrupted" => "(Stopped.)",
            _ => null,
        };
        if (line is not null)
        {
            output.WriteLine(line);
        }
    }

    private async Task<int> Say(string session, string text, bool wait, CancellationToken cancellation = default)
    {
        if (!wait)
        {
            await service.Send(session, text, cancellation: cancellation);
            return 0;
        }

        TaskCompletionSource<int> ended = new(TaskCreationOptions.RunContinuationsAsynchronously);
        bool failed = false;
        Action<AgentEvent> follow = entry =>
        {
            if (entry.Kind == "reconnected")
            {
                error.WriteLine("The agent service was restarted; follow the work with auto-agent watch.");
                ended.TrySetResult(1);
            }

            if (entry.Session != session || entry.Kind == "input")
            {
                return;
            }

            Print(entry);
            failed |= entry.Kind == "failure";
            if (entry is { Kind: "state", Working: false })
            {
                ended.TrySetResult(failed ? 1 : 0);
            }
        };
        Action<IReadOnlyList<PendingQuestion>> asks = pending =>
        {
            foreach (PendingQuestion question in pending.Where(question => question.Session == session))
            {
                error.WriteLine($"The agent asks: {question.Text} (auto-agent answer {question.Id} <text>)");
            }
        };
        service.Activity += follow;
        service.QuestionsChanged += asks;
        try
        {
            await service.Send(session, text, cancellation: cancellation);
            return await ended.Task.WaitAsync(cancellation);
        }
        finally
        {
            service.Activity -= follow;
            service.QuestionsChanged -= asks;
        }
    }

    private async Task<int> Watch(string? session, CancellationToken cancellation = default)
    {
        Action<AgentEvent> follow = entry =>
        {
            if (session is null || entry.Session == session)
            {
                Print(entry);
            }
        };
        service.Activity += follow;
        try
        {
            // A first call makes sure that there is a service to watch.
            await service.Questions(cancellation);
            await Task.Delay(Timeout.Infinite, cancellation);
            return 0;
        }
        finally
        {
            service.Activity -= follow;
        }
    }
}
