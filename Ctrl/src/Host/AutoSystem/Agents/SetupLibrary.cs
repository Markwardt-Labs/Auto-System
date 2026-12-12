namespace Markwardt.ControlScript;

/// <summary>
/// The <c>Setup</c> namespace: the flow that creates or edits an agent (choose a provider, install its tool, sign in, then name the agent and choose its model). A flow is addressed by the identifier <c>Create</c> returns, and the flow of the first run by <c>FirstRun.AgentFlow</c>. The sign-in of the flow is part of its state.
/// </summary>
/// <param name="runtime">The agent layer.</param>
internal sealed class SetupLibrary(IAgentRuntime runtime) : IBuiltinLibrary
{
    private void Command(IBuiltinRegistry registry, string signature, string summary, Func<AutoSystem.IAgentSetup, BoundArguments, CancellationToken, Task> body)
        => registry.FunctionTaskSlot("Setup", signature, summary, async (arguments, cancellation) =>
        {
            runtime.Require("Changing an agent setup");
            return await runtime.Guard(async () =>
            {
                await body(runtime.Flows.Find(arguments.Text(0)), arguments, cancellation);
                return NullValue.Instance;
            });
        }, true, "Agents");

    /// <inheritdoc />
    public void Register(IBuiltinRegistry registry)
    {
        string owner = "Setup";
        registry.FunctionSlot(owner, "Create()", "Starts a flow at the choice of providers and returns its identifier.", _ =>
        {
            runtime.Require("Starting an agent setup");
            return new TextValue(runtime.Flows.Create());
        }, "Agents");
        registry.FunctionTaskSlot(owner, "Close(setup)", "Abandons a flow, which stops what it was running, and forgets it.", async (arguments, cancellation) =>
        {
            runtime.Require("Closing an agent setup");
            await runtime.Flows.Close(arguments.Text(0), cancellation);
            return NullValue.Instance;
        }, true, "Agents");
        registry.FunctionSlot(owner, "State(setup)", "Everything the pages of a flow show, as a Map: step (ChooseProvider, Install, SignIn, ChooseModel or Done), error, busy, providerId, providerName, apiKeyHint, log (the newest lines), preparation (Maps with name, state as Pending, Working, Done or Failed, and detail), signInStatus, percent, currentTask, editing (the agent being edited, or null), created (the agent once the step is Done) and login (null, or a Map with url, output, status and isAutomatic).", arguments =>
        {
            runtime.Require("Reading an agent setup");
            return runtime.Values.Script(runtime.Values.Setup(runtime.Flows.Find(arguments.Text(0))));
        }, "Agents");
        registry.FunctionSlot(owner, "Events(setup)", "A Stream of the state Maps of a flow, the first at once and then one whenever anything the pages show changed.", arguments =>
        {
            IInstanceContext context = runtime.Require("Following an agent setup");
            AutoSystem.IAgentSetup flow = runtime.Flows.Find(arguments.Text(0));
            return runtime.Follow(context, runtime.Signal(handler => flow.Changed += handler, handler => flow.Changed -= handler), _ => ValueTask.FromResult(runtime.Values.Script(runtime.Values.Setup(flow))));
        }, "Agents");
        Command(registry, "Reset(setup)", "Goes back to the choice of providers and forgets what was chosen.", (flow, _, cancellation) => flow.Reset(cancellation));
        Command(registry, "Edit(setup, agent)", "Starts at the page for the name, model and settings with an existing agent, whose provider cannot change.", async (flow, arguments, cancellation) => await flow.Edit(await runtime.Services.Agents.Get(arguments.Text(1), cancellation) ?? throw ScriptException.NotFoundError($"There is no agent '{arguments.Text(1)}'"), cancellation));
        Command(registry, "ChooseProvider(setup, provider)", "Chooses a provider and installs its tool; the flow reports its progress in its state.", (flow, arguments, cancellation) => flow.ChooseProvider(arguments.Text(1), cancellation));
        Command(registry, "RetryInstall(setup)", "Installs the chosen provider again after a failure.", (flow, _, cancellation) => flow.RetryInstall(cancellation));
        Command(registry, "ChangeProvider(setup)", "Goes back to the choice of providers.", (flow, _, cancellation) => flow.ChangeProvider(cancellation));
        Command(registry, "BeginLogin(setup)", "Starts, or restarts, the subscription sign-in: the provider's login runs, and its page opens in a browser window as soon as its address is known. The state's login says how far it is.", (flow, _, cancellation) => flow.BeginLogin(cancellation));
        Command(registry, "OpenBrowser(setup)", "Shows the sign-in window again.", (flow, _, cancellation) => flow.OpenBrowser(cancellation));
        Command(registry, "UseApiKey(setup, apiKey)", "Tries an API key and signs in with it when it works; otherwise the state's error says why.", (flow, arguments, cancellation) => flow.UseApiKey(arguments.Text(1), cancellation));
        Command(registry, "Finish(setup, name, model = null, settings = null)", "Creates the agent, or saves the one being edited, after downloading its model when that is not there yet. The step becomes Done.", (flow, arguments, cancellation) => flow.Finish(arguments.Text(1), arguments.OptionalText(2), runtime.Values.ParseSettings(arguments[3]), cancellation));
        registry.FunctionSlot(owner, "SubmitCode(setup, code)", "Gives the sign-in the code the page showed, for a sign-in that does not take it from the browser by itself.", arguments =>
        {
            runtime.Require("Signing in");
            runtime.Flows.Find(arguments.Text(0)).Login?.SubmitCode(arguments.Text(1));
            return NullValue.Instance;
        }, "Agents");
        registry.FunctionSlot(owner, "ClearError(setup)", "Clears the error of the state.", arguments =>
        {
            runtime.Require("Changing an agent setup");
            runtime.Flows.Find(arguments.Text(0)).ClearError();
            return NullValue.Instance;
        }, "Agents");
    }
}
