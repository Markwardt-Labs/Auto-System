namespace Markwardt.ControlScript;

/// <summary>
/// The <c>FirstRun</c> namespace: the wizard that gets a new machine online, protects it with a password, creates the first agent and lets the agent set the computer up.
/// </summary>
/// <param name="runtime">The agent layer.</param>
internal sealed class FirstRunLibrary(IAgentRuntime runtime) : IBuiltinLibrary
{
    private void Command(IBuiltinRegistry registry, string signature, string summary, Func<AutoSystem.IFirstRun, BoundArguments, CancellationToken, Task> body)
        => registry.FunctionTaskSlot("FirstRun", signature, summary, async (arguments, cancellation) =>
        {
            runtime.Require("Running the first run");
            return await runtime.Guard(async () =>
            {
                await body(runtime.Services.FirstRun, arguments, cancellation);
                return NullValue.Instance;
            });
        }, true, "Agents");

    /// <inheritdoc />
    public void Register(IBuiltinRegistry registry)
    {
        string owner = "FirstRun";
        registry.FunctionSlot(owner, "AgentFlow()", "The identifier of the agent creation flow that the Agent step shows, for the functions of Setup.", _ =>
        {
            runtime.Require("Reading the first run");
            return new TextValue(runtime.Flows.FirstRunId);
        }, "Agents");
        registry.FunctionSlot(owner, "State()", "What the pages show, as a Map: step (Network, Password, Agent, Setup or Done), error, busy, log (the newest lines), progress (null, or a Map with index, total, stepId, title, phase as Started, Succeeded, Failed or Working, summary, activity and output), percent and currentTask.", _ =>
        {
            runtime.Require("Reading the first run");
            return runtime.Values.Script(runtime.Values.FirstRun(runtime.Services.FirstRun));
        }, "Agents");
        registry.FunctionSlot(owner, "Events()", "A Stream of the state Maps, the first at once and then one whenever the step, log, progress or error changed.", _ =>
        {
            IInstanceContext context = runtime.Require("Following the first run");
            AutoSystem.IFirstRun firstRun = runtime.Services.FirstRun;
            return runtime.Follow(context, runtime.Signal(handler => firstRun.Changed += handler, handler => firstRun.Changed -= handler), _ => ValueTask.FromResult(runtime.Values.Script(runtime.Values.FirstRun(firstRun))));
        }, "Agents");
        Command(registry, "Start()", "Works out where to begin, resuming an earlier run.", (flow, _, cancellation) => flow.Start(cancellation));
        Command(registry, "ConfirmNetwork()", "Continues from the network page once the machine is online.", (flow, _, cancellation) => flow.ConfirmNetwork(cancellation));
        Command(registry, "SetPassword(password)", "Sets the password that unlocks the computer and moves on.", (flow, arguments, cancellation) => flow.SetPassword(arguments.Text(0), cancellation));
        Command(registry, "RunSetup()", "Runs, or runs again, the agent's setup of the computer. It returns when the setup ended, so start it as a task to keep the pages responsive.", (flow, _, cancellation) => flow.RunSetup(cancellation));
        registry.FunctionSlot(owner, "SkipPassword()", "Moves on without a password.", _ =>
        {
            runtime.Require("Running the first run");
            runtime.Services.FirstRun.SkipPassword();
            return NullValue.Instance;
        }, "Agents");
        registry.FunctionSlot(owner, "ClearError()", "Forgets the error that is showing.", _ =>
        {
            runtime.Require("Running the first run");
            runtime.Services.FirstRun.ClearError();
            return NullValue.Instance;
        }, "Agents");
    }
}
