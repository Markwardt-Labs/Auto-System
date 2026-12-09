namespace Markwardt.ControlScript;

/// <summary>
/// Registers the namespaces that expose the agent machinery of the core library to scripts: <c>Sessions</c>, <c>Agents</c>, <c>Providers</c>, <c>Questions</c>, <c>Setup</c>, <c>FirstRun</c>, <c>Boot</c> and <c>Tour</c>, all behind the <c>Agents</c> permission, and <c>Markdown</c>, which is pure. The core object graph is built only when a script first calls one of them.
/// </summary>
/// <param name="accessor">Finds the calling instance.</param>
/// <param name="services">The core services, built on first use.</param>
internal sealed class AgentsLibrary(IInstanceContextAccessor accessor, Lazy<IAutoSystemServices> services) : IBuiltinLibrary
{
    /// <inheritdoc />
    public void Register(IBuiltinRegistry registry)
    {
        IJsonFormat json = new JsonFormat();
        IAgentRuntime runtime = new AgentRuntime(accessor, services, json);
        IBuiltinLibrary[] libraries =
        [
            new SessionsLibrary(runtime),
            new AgentRosterLibrary(runtime),
            new ProvidersLibrary(runtime),
            new QuestionsLibrary(runtime),
            new SetupLibrary(runtime),
            new FirstRunLibrary(runtime),
            new BootLibrary(runtime),
            new MarkdownLibrary(new MarkdownParser(), json),
        ];
        foreach (IBuiltinLibrary library in libraries)
        {
            library.Register(registry);
        }
    }
}
