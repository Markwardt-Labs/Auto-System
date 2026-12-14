namespace Markwardt.AutoSystem;

/// <summary>The tool that lets the agent arrange to be asked again later.</summary>
public sealed class StandingTools(IStandingRequests requests) : IAgentToolSource
{
    /// <inheritdoc />
    public IReadOnlyList<PromptTool> Create(string session)
        =>
        [
            PromptTool.Create<StandingInput, StandingOutput>(
                "standing_requests",
                "Arranges for you to be asked something again by itself: at a time, repeatedly, or when something happens. Use it whenever the user wants something done later, regularly or whenever something occurs. Each run is a new session of its own that has only the request text, so put everything it needs into it. Actions: add (request and trigger), list, remove (id).",
                (input, cancellation) => Act(input, cancellation)),
        ];

    private async Task<StandingOutput> Act(StandingInput input, CancellationToken cancellation)
    {
        string message;
        try
        {
            switch (input.Action.Trim().ToLowerInvariant())
            {
                case "add":
                    StandingRequest added = await requests.Add(input.Request ?? string.Empty, input.Trigger ?? string.Empty, cancellation);
                    message = $"Added as number {added.Id}.";
                    break;
                case "remove":
                    message = await requests.Remove(input.Id ?? 0, cancellation) ? "Removed." : "There is no standing request with that number.";
                    break;
                case "list":
                    message = "These are the standing requests.";
                    break;
                default:
                    message = "The actions are add, list and remove.";
                    break;
            }
        }
        catch (ArgumentException exception)
        {
            message = exception.Message;
        }

        return new(message, [.. await requests.List(cancellation)]);
    }
}
