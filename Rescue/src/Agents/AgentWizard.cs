namespace Markwardt.AutoSystem.Rescue;

/// <summary>Sets agents up: installs their tool, signs in and picks a model.</summary>
internal interface IAgentWizard
{
    /// <summary>Walks the user through adding an agent.</summary>
    /// <param name="cancellation">Cancels the walk.</param>
    /// <returns>The agent, or <see langword="null" /> when the user gave up.</returns>
    Task<AgentEntry?> Add(CancellationToken cancellation = default);

    /// <summary>Installs and signs in what an agent that was set up earlier lacks.</summary>
    /// <param name="provider">The provider of the agent.</param>
    /// <param name="cancellation">Cancels the work.</param>
    /// <returns>Whether the agent can be talked to.</returns>
    Task<bool> Ready(IAgentProvider provider, CancellationToken cancellation = default);
}

/// <inheritdoc />
internal sealed class AgentWizard(
    IRescueConsole console,
    IAgentProviders providers,
    IAgentCredentials credentials,
    IAgentModels models,
    IAgentStore agents,
    Action<string>? openBrowser,
    TimeSpan? quiet = null) : IAgentWizard
{
    /// <inheritdoc />
    public async Task<AgentEntry?> Add(CancellationToken cancellation = default)
    {
        console.WriteLine();
        console.WriteLine("Add an agent:");
        for (int i = 0; i < providers.All.Count; i++)
        {
            console.WriteLine($"  {i + 1}. {providers.All[i].DisplayName} ({providers.All[i].Vendor}): {providers.All[i].Detail}");
        }

        if (await Choose("Number (Esc = back): ", providers.All.Count, null, cancellation) is not int choice)
        {
            return null;
        }

        IAgentProvider provider = providers.All[choice];
        if (!await Ready(provider, cancellation))
        {
            return null;
        }

        if (await ChooseModel(provider, cancellation) is not PromptModel model)
        {
            return null;
        }

        IReadOnlyList<AgentEntry> existing = await agents.List(cancellation);
        string name = provider.DisplayName;
        for (int number = 2; existing.Any(entry => entry.Name == name); number++)
        {
            name = $"{provider.DisplayName} {number}";
        }

        AgentEntry entry = new() { Id = Guid.NewGuid().ToString("N"), Name = name, ProviderId = provider.Id, ModelId = model.Id, Settings = models.DefaultSettings(provider, model) };
        await agents.Save(entry, cancellation);
        return entry;
    }

    /// <inheritdoc />
    public async Task<bool> Ready(IAgentProvider provider, CancellationToken cancellation = default)
    {
        if (!await provider.IsInstalled(cancellation))
        {
            string? answer = await console.ReadLine($"{provider.DisplayName} is not installed. Terms: {provider.TermsUrl}\nInstall it now? [Y/n] ", false, cancellation);
            if (answer is null || answer.Trim().StartsWith('n'))
            {
                return false;
            }

            if (!await provider.Install(Progress, cancellation))
            {
                console.WriteLine("The installation failed. Check the network with /network and try again.");
                return false;
            }
        }

        return await credentials.IsSignedIn(provider, cancellation) || await SignIn(provider, cancellation);
    }

    private void Progress(string line)
    {
        if (line.StartsWith("@progress ", StringComparison.Ordinal))
        {
            string[] parts = line.Split(' ', 3);
            console.WriteLine($"  {parts[1]}% {(parts.Length > 2 ? parts[2].ForScreen : "")}");
        }
        else if (line.Length > 0)
        {
            console.WriteLine("  " + line.OneLine(200));
        }
    }

    private async Task<int?> Choose(string prompt, int count, int? standard, CancellationToken cancellation = default)
    {
        while (true)
        {
            string? line = (await console.ReadLine(prompt, false, cancellation))?.Trim();
            if (line is null)
            {
                return null;
            }

            if (line.Length == 0 && standard is not null)
            {
                return standard;
            }

            if (int.TryParse(line, out int number) && number >= 1 && number <= count)
            {
                return number - 1;
            }

            if (line.Length == 0)
            {
                return null;
            }

            console.WriteLine($"Type a number from 1 to {count}.");
        }
    }

    private async Task<PromptModel?> ChooseModel(IAgentProvider provider, CancellationToken cancellation = default)
    {
        console.WriteLine("Asking for the models...");
        IReadOnlyList<PromptModel> list = await models.List(provider, cancellation);
        if (list.Count == 0)
        {
            console.WriteLine($"{provider.DisplayName} offers no model. Check the sign-in and the network.");
            return null;
        }

        int standard = Math.Max(0, list.Index().FirstOrDefault(pair => pair.Item.Id == provider.DefaultModel).Index);
        for (int i = 0; i < list.Count; i++)
        {
            console.WriteLine($" {(i == standard ? ">" : " ")}{i + 1}. {(list[i].Name ?? list[i].Id).OneLine(70)}");
        }

        if (await Choose($"Model (Enter = {standard + 1}): ", list.Count, standard, cancellation) is not int choice)
        {
            return null;
        }

        PromptModel model = list[choice];
        if (await provider.HasModel(model.Id, cancellation))
        {
            return model;
        }

        console.WriteLine("Downloading the model. This can take a long while.");
        if (await provider.PrepareModel(model.Id, Progress, cancellation))
        {
            return model;
        }

        console.WriteLine("The model could not be downloaded.");
        return null;
    }

    private async Task<bool> SignIn(IAgentProvider provider, CancellationToken cancellation = default)
    {
        console.WriteLine();
        console.WriteLine($"Sign in to {provider.DisplayName}. Terms: {provider.TermsUrl}");
        console.WriteLine("  1. With a subscription");
        console.WriteLine("  2. With an API key");
        return await Choose("Number (Enter = 1, Esc = back): ", 2, 0, cancellation) switch
        {
            0 => await SignInWithSubscription(provider, cancellation),
            1 => await SignInWithKey(provider, cancellation),
            _ => false,
        };
    }

    private async Task<bool> SignInWithKey(IAgentProvider provider, CancellationToken cancellation = default)
    {
        string? key = (await console.ReadLine($"API key ({provider.ApiKeyHint}): ", true, cancellation))?.Trim();
        if (string.IsNullOrEmpty(key))
        {
            return false;
        }

        console.WriteLine("Trying the key...");
        if (await credentials.SaveApiKey(provider, key, cancellation) is string error)
        {
            console.WriteLine(error.OneLine(300));
            return false;
        }

        return true;
    }

    private async Task<bool> SignInWithSubscription(IAgentProvider provider, CancellationToken cancellation = default)
    {
        await using IAgentLogin login = provider.BeginConsoleLogin();
        TimeSpan settle = quiet ?? TimeSpan.FromSeconds(1.5);
        int shown = 0;
        bool opened = false;
        bool Show()
        {
            string output = login.Output;
            bool grew = output.Length > shown;
            if (grew)
            {
                console.Write(output[shown..].ForScreen);
                shown = output.Length;
            }

            if (!opened && openBrowser is not null && login.Url is string url)
            {
                opened = true;
                openBrowser(url);
            }

            return grew;
        }

        console.WriteLine(openBrowser is null
            ? "Open the address that appears on another device. If it is too long to copy, press Esc and use an API key."
            : "A browser opens with the sign-in page. If it does not, open the address yourself.");
        console.WriteLine("Paste or type a code here if you are given one. Esc gives up.");
        while (!login.Completion.IsCompleted)
        {
            // The prompt waits until the tool is done talking, so that its words do not land in the middle of what is typed.
            long started = Stopwatch.GetTimestamp();
            long heard = started;
            while (!login.Completion.IsCompleted && (Stopwatch.GetElapsedTime(heard) < settle || (login.Url is null && Stopwatch.GetElapsedTime(started) < settle * 8)))
            {
                if (Show())
                {
                    heard = Stopwatch.GetTimestamp();
                }

                if (await console.Interrupted(cancellation))
                {
                    return false;
                }

                await Task.Delay(50, cancellation);
            }

            Show();
            if (login.Completion.IsCompleted)
            {
                break;
            }

            using CancellationTokenSource wake = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
            Task<string?> line = console.ReadLine("> ", false, wake.Token);
            if (await Task.WhenAny(line, login.Completion) != line)
            {
                await wake.CancelAsync();
                await line.ContinueWith(_ => { }, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
                console.WriteLine();
                break;
            }

            if (await line is not string code)
            {
                return false;
            }

            if (code.Trim().Length > 0)
            {
                login.SubmitCode(code);
            }
        }

        Show();
        bool signed = await login.Completion && await credentials.IsSignedIn(provider, cancellation);
        console.WriteLine(signed ? "Signed in." : "The sign-in did not work.");
        return signed;
    }
}
