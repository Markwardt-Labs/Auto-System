namespace Markwardt.ControlScript;

/// <summary>
/// The <c>Questions</c> namespace: what the agent asked the user and waits to hear back.
/// </summary>
/// <param name="runtime">The agent layer.</param>
internal sealed class QuestionsLibrary(IAgentRuntime runtime) : IBuiltinLibrary
{
    private JsonArray Pending()
        => [.. runtime.Services.Questions.Pending.Select(question => (JsonNode?)runtime.Values.Question(question))];

    /// <inheritdoc />
    public void Register(IBuiltinRegistry registry)
    {
        string owner = "Questions";
        registry.Function(owner, "Pending()", "The questions waiting for an answer, oldest first, as Maps with id, text and asked (an Iso8601 text).", _ =>
        {
            runtime.Require("Reading the agent's questions");
            return runtime.Values.Script(Pending());
        }, "Agents");
        registry.Function(owner, "Answer(question, answer)", "Answers a pending question by its identifier and returns whether there was such a question.", arguments =>
        {
            runtime.Require("Answering the agent");
            return ConditionValue.Of(runtime.Services.Questions.Answer((int)arguments.Integer(0), arguments.Text(1)));
        }, "Agents");
        registry.Function(owner, "Changes()", "A Stream of Maps, the first at once and then one whenever a question was added or answered: pending is the list of questions and asked is the newest question when one was added, otherwise null.", _ =>
        {
            IInstanceContext context = runtime.Require("Following the agent's questions");
            AutoSystem.IQuestionQueue queue = runtime.Services.Questions;
            int known = queue.Pending.Count;
            IEventFeed<string> feed = runtime.Signal(handler => queue.Changed += handler, handler => queue.Changed -= handler);
            return runtime.Follow(context, feed, _ =>
            {
                JsonArray pending = Pending();
                JsonNode? asked = pending.Count > known ? pending[^1]?.DeepClone() : null;
                known = pending.Count;
                return ValueTask.FromResult(runtime.Values.Script(new JsonObject { ["pending"] = pending, ["asked"] = asked }));
            });
        }, "Agents");
    }
}
