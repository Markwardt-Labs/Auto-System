namespace Markwardt.AutoSystem;

/// <summary>Whether an agent is signed in.</summary>
/// <param name="LoggedIn">True when the agent's command line tool is signed in.</param>
/// <param name="Method">How it is signed in, such as claude.ai.</param>
/// <param name="Plan">The subscription plan, when known.</param>
public sealed record AgentAuthStatus(bool LoggedIn, string? Method, string? Plan);
