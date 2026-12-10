namespace Markwardt.AutoSystem.Rescue;

/// <summary>What is known about the computer when the rescue app opens.</summary>
/// <param name="Findings">What looks wrong, in words for the user.</param>
/// <param name="Text">Everything an agent is told along with the first message.</param>
internal sealed record RescueBriefing(IReadOnlyList<string> Findings, string Text);
