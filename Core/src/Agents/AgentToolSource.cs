namespace Markwardt.AutoSystem;

/// <summary>Gives agent sessions more tools.</summary>
public interface IAgentToolSource
{
    /// <summary>Builds the tools of one session.</summary>
    /// <param name="session">The session identifier.</param>
    IReadOnlyList<PromptTool> Create(string session);
}
