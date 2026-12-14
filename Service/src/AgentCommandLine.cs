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
internal sealed class AgentCommandLine(IAgentService service, IQuestionAsker asker, TextWriter output, TextWriter error, IStandingRequests? standing = null, IBenchRunner? bench = null, IAgentAdder? adder = null) : IAgentCommandLine
{
    private readonly TurnWaiter turns = new(service);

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
          auto-agent standing                  what the agent is asked again by itself
          auto-agent standing add <trigger> <request>
                                               arrange one; quote the trigger, such as "daily 03:00"
          auto-agent standing remove|enable|disable <number>
          auto-agent agent-add <provider> [--model <id>] [--api-key-env <variable>]
                                               install and set up an agent without the shell
          auto-agent bench <tasks.json> [--only <name>] [--agent <id>] [--out <file>] [--dry-run]
                                               really do a list of requests and measure them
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
                case "standing" when standing is not null:
                    return await Standing(rest, cancellation);
                case "agent-add" when adder is not null && rest.Length > 0:
                    return await AddAgent(rest, cancellation);
                case "bench" when bench is not null && rest.Length > 0:
                    return await Bench(rest, cancellation);
                default:
                    output.WriteLine(Usage);
                    return command is "--help" or "-h" ? 0 : 2;
            }
        }
        catch (Exception exception) when (exception is AgentServiceException or ArgumentException or IOException or JsonException)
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

        TurnOutcome turn = await turns.Send(
            session,
            text,
            Print,
            question => error.WriteLine($"The agent asks: {question.Text} (auto-agent answer {question.Id} <text>)"),
            cancellation);
        return turn.Failed ? 1 : 0;
    }

    private async Task<int> Standing(string[] arguments, CancellationToken cancellation)
    {
        if (arguments.Length == 0 || arguments is ["list"])
        {
            foreach (StandingRequest request in await standing!.List(cancellation))
            {
                output.WriteLine($"{request.Id}. [{request.Trigger}]{(request.Enabled ? "" : " (off)")} {request.Request}");
            }

            return 0;
        }

        if (arguments[0] == "add" && arguments.Length > 2)
        {
            StandingRequest added = await standing!.Add(string.Join(' ', arguments[2..]), arguments[1], cancellation);
            output.WriteLine(added.Id);
            return 0;
        }

        if (arguments.Length == 2 && int.TryParse(arguments[1], out int number) && arguments[0] is "remove" or "enable" or "disable")
        {
            bool found = arguments[0] == "remove"
                ? await standing!.Remove(number, cancellation)
                : await standing!.Change(number, request => request with { Enabled = arguments[0] == "enable" }, cancellation);
            if (!found)
            {
                error.WriteLine($"There is no standing request {number}.");
            }

            return found ? 0 : 1;
        }

        output.WriteLine(Usage);
        return 2;
    }

    private async Task<int> AddAgent(string[] arguments, CancellationToken cancellation)
    {
        string? model = Option(arguments, "--model");
        string? variable = Option(arguments, "--api-key-env");
        string? key = variable is null ? null : Environment.GetEnvironmentVariable(variable);
        if (variable is not null && string.IsNullOrEmpty(key))
        {
            error.WriteLine($"The variable {variable} is empty.");
            return 1;
        }

        AgentEntry agent = await adder!.Add(arguments[0], model, key, output.WriteLine, cancellation);
        output.WriteLine($"{agent.Name} is set up.");
        return 0;
    }

    private async Task<int> Bench(string[] arguments, CancellationToken cancellation)
    {
        List<BenchTask> tasks = JsonSerializer.Deserialize<List<BenchTask>>(await File.ReadAllTextAsync(arguments[0], cancellation), AgentProtocol.Json) ?? [];
        if (Option(arguments, "--only") is string only)
        {
            tasks = [.. tasks.Where(task => task.Name.Contains(only, StringComparison.OrdinalIgnoreCase))];
        }

        Action<BenchResult> print = result => output.WriteLine($"{result.Outcome,-7} {result.Seconds,7:0.0}s  {result.Name}");
        IReadOnlyList<BenchResult> results = arguments.Contains("--dry-run") ? await bench!.Verify(tasks, print, cancellation) : await bench!.Run(tasks, Option(arguments, "--agent"), print, cancellation);
        double[] passed = [.. results.Where(result => result.Outcome == "pass").Select(result => result.Seconds).Order()];
        output.WriteLine($"{passed.Length} of {results.Count} passed{(passed.Length > 0 ? $", median {passed[passed.Length / 2]:0.0}s" : "")}.");
        if (Option(arguments, "--out") is string file)
        {
            await File.WriteAllTextAsync(file, JsonSerializer.Serialize(results, AgentProtocol.Json), cancellation);
        }

        return passed.Length == results.Count ? 0 : 1;
    }

    private string? Option(string[] arguments, string name)
    {
        int index = Array.IndexOf(arguments, name);
        return index >= 0 && index + 1 < arguments.Length ? arguments[index + 1] : null;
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
