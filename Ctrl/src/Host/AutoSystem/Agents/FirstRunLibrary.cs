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
        }, true);

    /// <inheritdoc />
    public void Register(IBuiltinRegistry registry)
    {
        string owner = "FirstRun";
        registry.FunctionSlot(owner, "AgentFlow()", "The identifier of the agent creation flow that the Agent step shows, for the functions of Setup.", _ =>
        {
            runtime.Require("Reading the first run");
            return new TextValue(runtime.Flows.FirstRunId);
        });
        registry.FunctionSlot(owner, "State()", "What the pages show, as a Map: step (Network, Password, Agent, Setup or Done), error, busy, log (the newest lines), progress (null, or a Map with index, total, stepId, title, phase as Started, Succeeded, Failed or Working, summary, activity and output), percent and currentTask.", _ =>
        {
            runtime.Require("Reading the first run");
            return runtime.Values.Script(runtime.Values.FirstRun(runtime.Services.FirstRun));
        });
        registry.FunctionSlot(owner, "Events()", "A Stream of the state Maps, the first at once and then one whenever the step, log, progress or error changed.", _ =>
        {
            IInstanceContext context = runtime.Require("Following the first run");
            AutoSystem.IFirstRun firstRun = runtime.Services.FirstRun;
            return runtime.Follow(context, runtime.Signal(handler => firstRun.Changed += handler, handler => firstRun.Changed -= handler), _ => ValueTask.FromResult(runtime.Values.Script(runtime.Values.FirstRun(firstRun))));
        });
        Command(registry, "Start()", "Works out where to begin, resuming an earlier run.", (flow, _, cancellation) => flow.Start(cancellation));
        Command(registry, "ConfirmNetwork()", "Continues from the network page once the machine is online.", (flow, _, cancellation) => flow.ConfirmNetwork(cancellation));
        Command(registry, "SetPassword(password)", "Sets the password that unlocks the computer and moves on.", (flow, arguments, cancellation) => flow.SetPassword(arguments.Text(0), cancellation));
        Command(registry, "RunSetup()", "Runs, or runs again, the agent's setup of the computer. It returns when the setup ended, so start it as a task to keep the pages responsive.", (flow, _, cancellation) => flow.RunSetup(cancellation));
        registry.FunctionSlot(owner, "SkipPassword()", "Moves on without a password.", _ =>
        {
            runtime.Require("Running the first run");
            runtime.Services.FirstRun.SkipPassword();
            return NullValue.Instance;
        });
        registry.FunctionSlot(owner, "LockPasswordIsSet()", "Whether a password is needed to unlock the computer.", _ =>
        {
            runtime.Require("Reading the lock password");
            return ConditionValue.Of(runtime.Services.LockPassword.IsSet);
        });
        registry.FunctionTaskSlot(owner, "ChangeLockPassword(password)", "Sets or replaces the password that unlocks the computer, without touching the first run. Only the user should type it, never the agent.", async (arguments, cancellation) =>
        {
            runtime.Require("Changing the lock password");
            string password = arguments.Text(0);
            if (password.Length == 0)
            {
                throw ScriptException.ValueError("The password cannot be empty; remove it instead.");
            }

            await runtime.Guard(async () =>
            {
                await runtime.Services.LockPassword.Set(password, cancellation);
                return NullValue.Instance;
            });
            return NullValue.Instance;
        }, true);
        registry.FunctionSlot(owner, "RemoveLockPassword()", "Removes the lock password, so that any key unlocks.", _ =>
        {
            runtime.Require("Changing the lock password");
            runtime.Services.LockPassword.Clear();
            return NullValue.Instance;
        });
        registry.FunctionSlot(owner, "ClearError()", "Forgets the error that is showing.", _ =>
        {
            runtime.Require("Running the first run");
            runtime.Services.FirstRun.ClearError();
            return NullValue.Instance;
        });
    }
}
