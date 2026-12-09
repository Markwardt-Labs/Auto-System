namespace Markwardt.AutoSystem;

/// <summary>A question the agent asked the user.</summary>
/// <param name="Id">The identifier used to answer it.</param>
/// <param name="Text">The question.</param>
/// <param name="Asked">When it was asked.</param>
public sealed record PendingQuestion(int Id, string Text, DateTimeOffset Asked);
