namespace Markwardt.ControlScript;

/// <summary>
/// Turns what the core library knows about agents into the maps scripts read, and the maps scripts write back into core types. Keys are camelCase because they are data.
/// </summary>
internal interface IAgentValues
{
    /// <summary>
    /// Converts a Json tree to a script value.
    /// </summary>
    /// <param name="node">The tree, or <see langword="null" /> for the null value.</param>
    /// <returns>The value.</returns>
    ScriptValue Script(JsonNode? node);

    /// <summary>
    /// Describes an agent.
    /// </summary>
    /// <param name="agent">The agent.</param>
    /// <param name="defaultId">The identifier of the default agent.</param>
    /// <returns>The map.</returns>
    JsonObject Agent(AutoSystem.AgentEntry agent, string? defaultId);

    /// <summary>
    /// Describes a provider.
    /// </summary>
    /// <param name="provider">The provider.</param>
    /// <returns>The map.</returns>
    JsonObject Provider(AutoSystem.IAgentProvider provider);

    /// <summary>
    /// Describes a model with the settings it offers.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <param name="isDefault">Whether the provider runs it when an agent names none.</param>
    /// <returns>The map.</returns>
    JsonObject Model(LiveAi.PromptModel model, bool isDefault);

    /// <summary>
    /// Describes a question the agent asked.
    /// </summary>
    /// <param name="question">The question.</param>
    /// <returns>The map.</returns>
    JsonObject Question(AutoSystem.PendingQuestion question);

    /// <summary>
    /// Describes an event of a session.
    /// </summary>
    /// <param name="agentEvent">The event.</param>
    /// <returns>The map.</returns>
    JsonObject Event(AutoSystem.AgentEvent agentEvent);

    /// <summary>
    /// Describes everything the pages of an agent creation flow show.
    /// </summary>
    /// <param name="setup">The flow.</param>
    /// <returns>The map.</returns>
    JsonObject Setup(AutoSystem.IAgentSetup setup);

    /// <summary>
    /// Describes everything the pages of the first run show, except the agent flow.
    /// </summary>
    /// <param name="firstRun">The first run.</param>
    /// <returns>The map.</returns>
    JsonObject FirstRun(AutoSystem.IFirstRun firstRun);

    /// <summary>
    /// Reads an agent from a script map.
    /// </summary>
    /// <param name="value">The map with <c>name</c>, <c>providerId</c> and optionally <c>id</c>, <c>modelId</c> and <c>settings</c>.</param>
    /// <returns>The agent; one without an identifier gets a new one.</returns>
    AutoSystem.AgentEntry ParseAgent(ScriptValue value);

    /// <summary>
    /// Reads model setting values from a script map.
    /// </summary>
    /// <param name="value">A map of setting identifier to value, or null.</param>
    /// <returns>The values as text.</returns>
    IReadOnlyDictionary<string, string> ParseSettings(ScriptValue value);
}

/// <inheritdoc />
/// <param name="json">Converts between Json and script values.</param>
internal sealed class AgentValues(IJsonFormat json) : IAgentValues
{
    private readonly int logLines = 200;

    private JsonArray Lines(IReadOnlyList<string> log)
        => [.. log.TakeLast(logLines).Select(line => JsonValue.Create(line))];

    private JsonObject Setting(LiveAi.PromptModelSetting setting)
        => new()
        {
            ["id"] = setting.Id,
            ["name"] = setting.Name,
            ["description"] = setting.Description,
            ["kind"] = setting.Kind.ToString(),
            ["choices"] = new JsonArray([.. (setting.Choices ?? []).Select(choice => JsonValue.Create(choice))]),
            ["minimum"] = setting.Minimum is null ? null : JsonValue.Create((double)setting.Minimum.Value),
            ["maximum"] = setting.Maximum is null ? null : JsonValue.Create((double)setting.Maximum.Value),
            ["default"] = setting.Default,
        };

    private JsonObject Login(AutoSystem.ISignInSession login)
        => new() { ["url"] = login.Url, ["output"] = login.Output, ["status"] = login.Status, ["isAutomatic"] = login.IsAutomatic };

    /// <inheritdoc />
    public ScriptValue Script(JsonNode? node)
        => node is null ? NullValue.Instance : json.Parse(node.ToJsonString());

    /// <inheritdoc />
    public JsonObject Agent(AutoSystem.AgentEntry agent, string? defaultId)
        => new()
        {
            ["id"] = agent.Id,
            ["name"] = agent.Name,
            ["providerId"] = agent.ProviderId,
            ["modelId"] = agent.ModelId,
            ["settings"] = new JsonObject(agent.Settings.Select(setting => KeyValuePair.Create(setting.Key, (JsonNode?)JsonValue.Create(setting.Value)))),
            ["isDefault"] = agent.Id == defaultId,
        };

    /// <inheritdoc />
    public JsonObject Provider(AutoSystem.IAgentProvider provider)
        => new()
        {
            ["id"] = provider.Id,
            ["displayName"] = provider.DisplayName,
            ["vendor"] = provider.Vendor,
            ["termsUrl"] = provider.TermsUrl,
            ["badge"] = provider.Badge,
            ["detail"] = provider.Detail,
            ["apiKeyHint"] = provider.ApiKeyHint,
            ["signInCommand"] = provider.SignInCommand,
            ["requiresSignIn"] = provider.RequiresSignIn,
            ["defaultModel"] = provider.DefaultModel,
        };

    /// <inheritdoc />
    public JsonObject Model(LiveAi.PromptModel model, bool isDefault)
        => new()
        {
            ["id"] = model.Id,
            ["name"] = model.Name,
            ["description"] = model.Description,
            ["acceptsImages"] = model.AcceptsImages,
            ["callsTools"] = model.CallsTools,
            ["contextLimit"] = model.ContextLimit,
            ["maxContextLimit"] = model.MaxContextLimit,
            ["isDefault"] = isDefault,
            ["settings"] = new JsonArray([.. (model.Settings ?? []).Select(setting => (JsonNode?)Setting(setting))]),
        };

    /// <inheritdoc />
    public JsonObject Question(AutoSystem.PendingQuestion question)
        => new() { ["id"] = question.Id, ["text"] = question.Text, ["asked"] = question.Asked.ToString("O", CultureInfo.InvariantCulture) };

    /// <inheritdoc />
    public JsonObject Event(AutoSystem.AgentEvent agentEvent)
        => new()
        {
            ["session"] = agentEvent.Session,
            ["kind"] = agentEvent.Kind,
            ["text"] = agentEvent.Text,
            ["id"] = agentEvent.Id,
            ["name"] = agentEvent.Name,
            ["input"] = agentEvent.Input,
            ["output"] = agentEvent.Output,
            ["isError"] = agentEvent.IsError,
            ["working"] = agentEvent.Working,
            ["reason"] = agentEvent.Reason,
        };

    /// <inheritdoc />
    public JsonObject Setup(AutoSystem.IAgentSetup setup)
        => new()
        {
            ["step"] = setup.Step.ToString(),
            ["error"] = setup.Error,
            ["busy"] = setup.Busy,
            ["providerId"] = setup.Provider?.Id,
            ["providerName"] = setup.Provider?.DisplayName,
            ["apiKeyHint"] = setup.Provider?.ApiKeyHint,
            ["log"] = Lines(setup.Log),
            ["preparation"] = new JsonArray([.. setup.Preparation.Select(item => (JsonNode?)new JsonObject { ["name"] = item.Name, ["state"] = item.State.ToString(), ["detail"] = item.Detail })]),
            ["signInStatus"] = setup.SignInStatus,
            ["percent"] = setup.Percent,
            ["currentTask"] = setup.CurrentTask,
            ["editing"] = setup.Editing is null ? null : Agent(setup.Editing, null),
            ["created"] = setup.Created is null ? null : Agent(setup.Created, null),
            ["login"] = setup.Login is null ? null : Login(setup.Login),
        };

    /// <inheritdoc />
    public JsonObject FirstRun(AutoSystem.IFirstRun firstRun)
    {
        AutoSystem.SetupProgress? progress = firstRun.Progress;
        return new()
        {
            ["step"] = firstRun.Step.ToString(),
            ["error"] = firstRun.Error,
            ["busy"] = firstRun.Busy,
            ["log"] = Lines(firstRun.Log),
            ["progress"] = progress is null ? null : new JsonObject
            {
                ["index"] = progress.Index,
                ["total"] = progress.Total,
                ["stepId"] = progress.StepId,
                ["title"] = progress.Title,
                ["phase"] = progress.Phase.ToString(),
                ["summary"] = progress.Summary,
                ["activity"] = progress.Activity,
                ["output"] = progress.Output,
            },
            ["percent"] = firstRun.Percent,
            ["currentTask"] = firstRun.CurrentTask,
        };
    }

    /// <inheritdoc />
    public AutoSystem.AgentEntry ParseAgent(ScriptValue value)
    {
        if (value is not MapValue map)
        {
            throw ScriptException.TypeError("An agent must be a Map");
        }

        return new AutoSystem.AgentEntry
        {
            Id = map.Get("id") is TextValue { Text.Length: > 0 } id ? id.Text : Guid.NewGuid().ToString("N"),
            Name = map.Get("name") is TextValue name ? name.Text : throw ScriptException.ValueError("An agent needs a name"),
            ProviderId = map.Get("providerId") is TextValue provider ? provider.Text : throw ScriptException.ValueError("An agent needs a providerId"),
            ModelId = map.Get("modelId") is TextValue model ? model.Text : null,
            Settings = ParseSettings(map.Get("settings")),
        };
    }

    /// <inheritdoc />
    public IReadOnlyDictionary<string, string> ParseSettings(ScriptValue value)
        => value is MapValue map ? map.Entries.ToDictionary(entry => entry.Key, entry => entry.Value.ToText(), StringComparer.Ordinal) : new Dictionary<string, string>();
}
