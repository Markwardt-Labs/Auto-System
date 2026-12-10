namespace Markwardt.AutoSystem.Rescue;

/// <summary>A question the agent put to the user.</summary>
/// <param name="Text">The question.</param>
/// <param name="Answer">Takes the answer.</param>
internal sealed record AgentQuestion(string Text, TaskCompletionSource<string> Answer);
