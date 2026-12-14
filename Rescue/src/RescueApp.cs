namespace Markwardt.AutoSystem.Rescue;

/// <summary>The rescue app as the user sees it: what looks wrong, which agent to ask, and the conversation.</summary>
internal interface IRescueApp
{
    /// <summary>Runs until the user quits.</summary>
    /// <param name="cancellation">Closes the app.</param>
    Task Run(CancellationToken cancellation = default);
}

/// <inheritdoc />
internal sealed class RescueApp(
    IRescueConsole console,
    IAgentStore agents,
    IAgentProviders providers,
    IBriefingBuilder briefings,
    IAgentWizard wizard,
    INetworkMenu networkMenu,
    INetworkManager network,
    IRescueChat chat,
    IScriptHistory history,
    IScriptReset reset,
    IRepairNotes notes,
    ISnapshots snapshots,
    bool inWindow,
    IAgentService? chats = null) : IRescueApp
{
    private AgentEntry? agent;
    private IRescueConversation? conversation;
    private RescueBriefing? briefing;
    private string? attached;
    private string? news;
    private bool quit;

    /// <inheritdoc />
    public async Task Run(CancellationToken cancellation = default)
    {
        quit = false;
        agent = null;
        attached = null;
        news = null;
        await console.Unlock(cancellation);
        console.Clear();
        console.WriteLine("Auto System Rescue");
        console.WriteLine("Looking at the computer...");
        try
        {
            briefing = await briefings.Build(inWindow, cancellation);
            console.WriteLine();
            foreach (string finding in briefing.Findings)
            {
                console.WriteLine("! " + finding.ForScreen);
            }

            if (briefing.Findings.Count == 0)
            {
                console.WriteLine("Nothing looks wrong at first sight.");
            }

            await Safely(() => Waiting(cancellation), cancellation);
            await Safely(() => FirstChoice(cancellation), cancellation);
            while (!quit)
            {
                console.WriteLine();
                string? line = await console.ReadLine(attached is not null ? $"{attached} > " : agent is null ? "(no agent) > " : $"{agent.Name} > ", false, cancellation);
                if (line is not null && line.Trim().Length > 0)
                {
                    await Safely(() => Handle(line.Trim(), cancellation), cancellation);
                }
            }
        }
        finally
        {
            await Close();
        }
    }

    // The app is what is left when other things are broken, so no failure of one action may end it.
    private async Task Safely(Func<Task> action, CancellationToken cancellation = default)
    {
        try
        {
            await action();
        }
        catch (Exception exception) when (!cancellation.IsCancellationRequested)
        {
            console.WriteLine("That did not work: " + exception.Message.OneLine(400));
        }
    }

    private async Task Close()
    {
        if (conversation is not null)
        {
            await conversation.DisposeAsync();
            conversation = null;
        }
    }

    private async Task FirstChoice(CancellationToken cancellation = default)
    {
        if ((await agents.List(cancellation)).Count > 0)
        {
            await ChooseAgent(cancellation);
            return;
        }

        console.WriteLine();
        console.WriteLine("No agent is set up yet.");
        if (!await network.IsOnline(cancellation))
        {
            await networkMenu.Show(cancellation);
        }

        await Use(await wizard.Add(cancellation), cancellation);
    }

    private async Task ChooseAgent(CancellationToken cancellation = default)
    {
        while (!quit)
        {
            IReadOnlyList<AgentEntry> list = await agents.List(cancellation);
            AgentEntry? standard = await agents.GetDefault(cancellation);
            console.WriteLine();
            for (int i = 0; i < list.Count; i++)
            {
                console.WriteLine($" {(list[i].Id == standard?.Id ? ">" : " ")}{i + 1}. {list[i].Name.OneLine(40)} ({providers.Find(list[i].ProviderId)?.DisplayName ?? "unavailable"})");
            }

            console.WriteLine("  a. Add an agent");
            string? choice = (await console.ReadLine("Agent (Enter = the one marked >): ", false, cancellation))?.Trim();
            if (choice is null)
            {
                return;
            }

            if (choice.StartsWith('/'))
            {
                await Safely(() => Handle(choice, cancellation), cancellation);
                if (choice == "/agents")
                {
                    return;
                }
            }
            else if (choice == "a")
            {
                if (await Use(await wizard.Add(cancellation), cancellation))
                {
                    return;
                }
            }
            else if (choice.Length == 0)
            {
                if (await Use(standard, cancellation))
                {
                    return;
                }
            }
            else if (int.TryParse(choice, out int number) && number >= 1 && number <= list.Count)
            {
                if (await Use(list[number - 1], cancellation))
                {
                    return;
                }
            }
        }
    }

    private async Task<bool> Use(AgentEntry? entry, CancellationToken cancellation = default)
    {
        if (entry is null)
        {
            return false;
        }

        IAgentProvider? provider = providers.Find(entry.ProviderId);
        if (provider is null || !await wizard.Ready(provider, cancellation))
        {
            return false;
        }

        await Close();
        attached = null;
        agent = entry;
        console.WriteLine();
        console.WriteLine($"New conversation with {entry.Name.OneLine(40)}. Say what is wrong. /help lists the commands.");
        return true;
    }

    private async Task Handle(string line, CancellationToken cancellation = default)
    {
        switch (line)
        {
            case "/quit" or "/exit":
                quit = true;
                break;
            case "/help":
                console.WriteLine("/agents   choose or add an agent; starts a new conversation");
                console.WriteLine("/network  get the computer online");
                console.WriteLine("/chats    go on with a conversation of the shell");
                console.WriteLine("/new      back to a new repair conversation");
                console.WriteLine("/questions  answer what your agents wait to hear");
                console.WriteLine("/reset    restore the shell scripts the system shipped with");
                console.WriteLine("/undo     put the system back to an earlier saved state");
                console.WriteLine("/quit     close this program");
                break;
            case "/agents":
                await ChooseAgent(cancellation);
                break;
            case "/network":
                await networkMenu.Show(cancellation);
                break;
            case "/reset":
                await Reset(cancellation);
                break;
            case "/undo":
                await Undo(cancellation);
                break;
            case "/chats":
                await Chats(cancellation);
                break;
            case "/new":
                await Close();
                attached = null;
                console.WriteLine("The next message starts a new repair conversation.");
                break;
            case "/questions":
                await Answer(cancellation);
                break;
            default:
                if (line.StartsWith('/'))
                {
                    console.WriteLine("There is no such command. /help lists them.");
                }
                else
                {
                    await Say(line, cancellation);
                }

                break;
        }
    }

    private async Task Waiting(CancellationToken cancellation = default)
    {
        if (chats is null)
        {
            return;
        }

        try
        {
            int waiting = (await chats.Questions(cancellation)).Count;
            if (waiting > 0)
            {
                console.WriteLine($"! {(waiting == 1 ? "A question of your agent waits" : $"{waiting} questions of your agents wait")} for an answer. /questions shows them.");
            }
        }
        catch (AgentServiceException)
        {
            console.WriteLine("! The agent service of the shell does not answer. Repairs here do not need it.");
        }
    }

    private async Task Answer(CancellationToken cancellation = default)
    {
        IReadOnlyList<PendingQuestion> pending = chats is null ? [] : await chats.Questions(cancellation);
        if (pending.Count == 0)
        {
            console.WriteLine("No question waits for an answer.");
            return;
        }

        foreach (PendingQuestion question in pending)
        {
            console.WriteLine("The agent asks: " + question.Text.ForScreen);
            string? answer = await console.ReadLine("Your answer (Enter = leave it): ", false, cancellation);
            if (!string.IsNullOrWhiteSpace(answer))
            {
                await chats!.Answer(question.Id, answer.Trim(), cancellation);
            }
        }
    }

    private async Task Chats(CancellationToken cancellation = default)
    {
        if (chats is null)
        {
            console.WriteLine("This computer has no agent service.");
            return;
        }

        SessionSummary[] open = [.. (await chats.List(cancellation)).Where(session => session.CompletedAt is null).Take(15)];
        if (open.Length == 0)
        {
            console.WriteLine("The shell has no open conversation.");
            return;
        }

        for (int i = 0; i < open.Length; i++)
        {
            console.WriteLine($"  {i + 1}. {(open[i].Name ?? open[i].Id).OneLine(60)}{(open[i].Working ? " (working)" : "")}");
        }

        string? choice = (await console.ReadLine("Conversation (Enter = none): ", false, cancellation))?.Trim();
        if (!int.TryParse(choice, out int number) || number < 1 || number > open.Length)
        {
            return;
        }

        SessionSummary chosen = open[number - 1];
        await Close();
        ServiceConversation joined = new(console, chats, chosen.Id);
        await joined.Recall(cancellation);
        conversation = joined;
        attached = (chosen.Name ?? "conversation").OneLine(40);
        if (chosen.Working)
        {
            await joined.Follow(cancellation);
        }
    }

    private async Task Say(string line, CancellationToken cancellation = default)
    {
        if (agent is null && attached is null)
        {
            console.WriteLine("Choose an agent first with /agents.");
            return;
        }

        List<string> told = [];
        if (conversation is null or { Broken: true })
        {
            await Close();
            conversation = await chat.Open(agent!, cancellation);
            if (briefing is not null)
            {
                told.Add(briefing.Text);
            }
        }

        if (news is not null)
        {
            told.Add(news);
            news = null;
        }

        await conversation.Say(line, told, cancellation);
    }

    private async Task<bool> Confirm(string question, CancellationToken cancellation = default)
        => (await console.ReadLine(question + " [y/N] ", false, cancellation))?.Trim().StartsWith('y') == true;

    private async Task Reset(CancellationToken cancellation = default)
    {
        string[] changed = [.. reset.Differences().Where(difference => difference.Change != ScriptChange.Added).Select(difference => $"{difference.Script} ({difference.Change.ToString().ToLowerInvariant()})")];
        foreach (string script in changed)
        {
            console.WriteLine("  " + script.OneLine(100));
        }

        if (!await Confirm(changed.Length == 0
            ? "The shipped scripts are unchanged. Repair the ownership of the scripts folder anyway?"
            : "Restore these shipped scripts? Your own scripts stay as they are, and the present versions are kept in the history.", cancellation))
        {
            return;
        }

        try
        {
            await history.Record(cancellation);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            console.WriteLine("The present versions could not be saved: " + exception.Message.OneLine(200));
            if (!await Confirm("Restore anyway and lose them?", cancellation))
            {
                return;
            }
        }

        IReadOnlyList<string> restored = await reset.Reset(cancellation);
        string summary = restored.Count == 0 ? "no script needed restoring" : "restored " + string.Join(", ", restored);
        console.WriteLine(restored.Count == 0 ? "Done." : $"Restored {restored.Count} script{(restored.Count == 1 ? "" : "s")}. The shell loads them by itself.");
        news = $"Note: the user just ran /reset ({summary}).";
        try
        {
            await notes.Add($"The user reset the shipped scripts: {summary}. Earlier versions are in the history.", cancellation);
            await history.Record(cancellation);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            console.WriteLine("The reset could not be written down: " + exception.Message.OneLine(200));
        }
    }

    private async Task Undo(CancellationToken cancellation = default)
    {
        Snapshot[] saved = [.. (await snapshots.List(cancellation)).Take(10)];
        if (saved.Length == 0)
        {
            console.WriteLine("There is no saved state of the system to go back to.");
            return;
        }

        for (int i = 0; i < saved.Length; i++)
        {
            console.WriteLine($"  {i + 1}. {saved[i].Taken.ToLocalTime():yyyy-MM-dd HH:mm}  {saved[i].Label.OneLine(60)}");
        }

        string? choice = (await console.ReadLine("Go back to (Enter = none): ", false, cancellation))?.Trim();
        if (!int.TryParse(choice, out int number) || number < 1 || number > saved.Length)
        {
            return;
        }

        Snapshot chosen = saved[number - 1];
        console.WriteLine("Changed since then:");
        foreach (string line in (await snapshots.Changes(chosen.Id, cancellation)).Split('\n').Take(30))
        {
            console.WriteLine("  " + line.OneLine(100));
        }

        if (!await Confirm("Put the system back to that state? Software and system changes made since are undone. Your own files stay as they are.", cancellation))
        {
            return;
        }

        await snapshots.Restore(chosen.Id, cancellation);
        console.WriteLine("Done. Restart the computer to go back. What is changed in the system before that is lost.");
        string summary = $"the system goes back to the state saved {chosen.Taken:u} ({chosen.Label.OneLine(60)}) at the next restart";
        news = $"Note: the user just ran /undo: {summary}.";
        await notes.Add($"The user ran /undo: {summary}.", cancellation);
    }
}
