namespace Markwardt.AutoSystem;

/// <summary>Asks the agent to prove it works before the long setup starts.</summary>
public interface IAgentReadyCheck
{
    /// <summary>Runs the check in a session.</summary>
    /// <param name="session">The agent session.</param>
    /// <param name="cancellation">Cancels the check.</param>
    Task<ReadyResult> Run(IPromptSession session, CancellationToken cancellation = default);
}

/// <inheritdoc />
public sealed class AgentReadyCheck : IAgentReadyCheck
{
    /// <summary>Gets the request sent to the agent.</summary>
    public static string Prompt { get; } = "Ready check, nothing else: with your shell tool run `echo auto-system-ready` and then `sudo -n true`. Answer succeeded=true only if the first printed auto-system-ready and the second exited with 0, and put a very short sentence in summary. Do not change anything on the machine.";

    /// <inheritdoc />
    public async Task<ReadyResult> Run(IPromptSession session, CancellationToken cancellation = default)
    {
        try
        {
            StepResult result = await session.Request<StepResult>(Prompt, null, cancellation);
            return new ReadyResult(result.Succeeded, result.Summary);
        }
        catch (PromptSessionException exception)
        {
            return new ReadyResult(false, exception.Message);
        }
    }
}
