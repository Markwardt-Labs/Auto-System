namespace Markwardt.ControlScript;

/// <summary>
/// The <c>Providers</c> namespace: the services an agent can run on, whether each is installed and signed in, the models it offers and the API keys the user gave.
/// </summary>
/// <param name="runtime">The agent layer.</param>
internal sealed class ProvidersLibrary(IAgentRuntime runtime) : IBuiltinLibrary
{
    private AutoSystem.IAgentProvider Find(string id)
        => runtime.Services.Providers.Find(id) ?? throw ScriptException.NotFoundError($"There is no provider '{id}'");

    private async Task<ScriptValue> Status(AutoSystem.IAgentProvider provider, CancellationToken cancellation)
    {
        AutoSystem.AgentAuthStatus auth = await provider.GetAuthStatus(cancellation);
        return runtime.Values.Script(new JsonObject
        {
            ["installed"] = await provider.IsInstalled(cancellation),
            ["signedIn"] = await runtime.Services.Credentials.IsSignedIn(provider, cancellation),
            ["loggedIn"] = auth.LoggedIn,
            ["method"] = auth.Method,
            ["plan"] = auth.Plan,
            ["hasApiKey"] = !string.IsNullOrEmpty(await runtime.Services.Credentials.GetApiKey(provider.Id, cancellation)),
        });
    }

    private async Task<ScriptValue> Models(AutoSystem.IAgentProvider provider, CancellationToken cancellation)
        => runtime.Values.Script(new JsonArray([.. (await runtime.Services.Models.List(provider, cancellation)).Select(model => (JsonNode?)runtime.Values.Model(model, model.Id == provider.DefaultModel))]));

    private async Task<ScriptValue> DefaultSettings(AutoSystem.IAgentProvider provider, string modelId, CancellationToken cancellation)
    {
        LiveAi.PromptModel model = (await runtime.Services.Models.List(provider, cancellation)).FirstOrDefault(candidate => candidate.Id == modelId) ?? throw ScriptException.NotFoundError($"The provider '{provider.Id}' has no model '{modelId}'");
        return runtime.Values.Script(new JsonObject(runtime.Services.Models.DefaultSettings(provider, model).Select(setting => KeyValuePair.Create(setting.Key, (JsonNode?)JsonValue.Create(setting.Value)))));
    }

    /// <inheritdoc />
    public void Register(IBuiltinRegistry registry)
    {
        string owner = "Providers";
        registry.FunctionSlot(owner, "List()", "The providers as Maps with id, displayName, vendor, termsUrl, badge (the letter of its logo), detail, apiKeyHint, signInCommand, requiresSignIn and defaultModel.", _ =>
        {
            runtime.Require("Listing agent providers");
            return runtime.Values.Script(new JsonArray([.. runtime.Services.Providers.All.Select(provider => (JsonNode?)runtime.Values.Provider(provider))]));
        }, "Agents");
        registry.FunctionTaskSlot(owner, "Status(provider)", "Whether a provider's tool is installed and signed in, as a Map with installed, signedIn (installed or not), loggedIn (the tool's own subscription), method, plan and hasApiKey.", async (arguments, cancellation) =>
        {
            runtime.Require("Reading a provider's sign-in");
            return await runtime.Guard(() => Status(Find(arguments.Text(0)), cancellation));
        }, true, "Agents");
        registry.FunctionTaskSlot(owner, "Models(provider)", "The models a provider offers for the account, as Maps with id, name, description, acceptsImages, callsTools, contextLimit, maxContextLimit, isDefault and settings (Maps with id, name, description, kind as Choice, Toggle or Number, choices, minimum, maximum and default). Nothing is listed for a tool that is not installed.", async (arguments, cancellation) =>
        {
            runtime.Require("Listing models");
            return await runtime.Guard(() => Models(Find(arguments.Text(0)), cancellation));
        }, true, "Agents");
        registry.FunctionTaskSlot(owner, "DefaultSettings(provider, model)", "The values a model's settings start with, as a Map of setting identifier to value.", async (arguments, cancellation) =>
        {
            runtime.Require("Reading model settings");
            return await runtime.Guard(() => DefaultSettings(Find(arguments.Text(0)), arguments.Text(1), cancellation));
        }, true, "Agents");
        registry.FunctionTaskSlot(owner, "SaveApiKey(provider, apiKey)", "Tries an API key with the provider's tool and keeps it when it works. Returns null when the key works, otherwise what is wrong with it.", async (arguments, cancellation) =>
        {
            runtime.Require("Saving an API key");
            return await runtime.Guard(async () =>
            {
                string? problem = await runtime.Services.Credentials.SaveApiKey(Find(arguments.Text(0)), arguments.Text(1), cancellation);
                return problem is null ? NullValue.Instance : new TextValue(problem);
            });
        }, true, "Agents");
    }
}
