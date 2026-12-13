namespace Markwardt.ControlScript;

/// <summary>
/// The <c>Questions</c> namespace: what the agent asked the user and waits to hear back.
/// </summary>
/// <param name="runtime">The agent layer.</param>
internal sealed class QuestionsLibrary(IAgentRuntime runtime) : IBuiltinLibrary
{
    private JsonArray List(IReadOnlyList<AutoSystem.PendingQuestion> pending)
        => [.. pending.Select(question => (JsonNode?)runtime.Values.Question(question))];

    /// <inheritdoc />
    public void Register(IBuiltinRegistry registry)
    {
        string owner = "Questions";
        registry.FunctionTaskSlot(owner, "Pending()", "The questions waiting for an answer, oldest first, as Maps with id, text and asked (an Iso8601 text).", async (_, cancellation) =>
        {
            runtime.Require("Reading the agent's questions");
            return await runtime.Guard(async () => runtime.Values.Script(List(await runtime.Services.AgentService.Questions(cancellation))));
        }, true);
        registry.FunctionTaskSlot(owner, "Answer(question, answer)", "Answers a pending question by its identifier and returns whether there was such a question.", async (arguments, cancellation) =>
        {
            runtime.Require("Answering the agent");
            return await runtime.Guard(async () => ConditionValue.Of(await runtime.Services.AgentService.Answer((int)arguments.Integer(0), arguments.Text(1), cancellation)));
        }, true);
        registry.FunctionSlot(owner, "Changes()", "A Stream of Maps, the first at once and then one whenever a question was added or answered: pending is the list of questions and asked is the newest question when one was added, otherwise null.", _ =>
        {
            IInstanceContext context = runtime.Require("Following the agent's questions");
            AutoSystem.IAgentService service = runtime.Services.AgentService;
            int? known = null;
            Action<IReadOnlyList<AutoSystem.PendingQuestion>>? handler = null;
            IEventFeed<string> feed = runtime.Signal(
                changed => service.QuestionsChanged += handler = _ => changed(),
                _ => service.QuestionsChanged -= handler);
            return runtime.Follow(context, feed, async _ =>
            {
                JsonArray pending;
                try
                {
                    pending = List(await service.Questions());
                }
                catch (AutoSystem.AgentServiceException)
                {
                    // The list comes again when the service is back.
                    pending = [];
                }

                int newest = pending.Count == 0 ? 0 : pending.Max(question => question!["id"]!.GetValue<int>());
                JsonNode? asked = known is int seen && newest > seen ? pending[^1]?.DeepClone() : null;
                known = Math.Max(newest, known ?? 0);
                return runtime.Values.Script(new JsonObject { ["pending"] = pending, ["asked"] = asked });
            });
        });
    }
}
