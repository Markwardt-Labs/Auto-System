namespace Markwardt.AutoSystem;

/// <summary>A question an agent asked the user.</summary>
/// <param name="Id">The identifier used to answer it.</param>
/// <param name="Text">The question.</param>
/// <param name="Asked">When it was asked.</param>
/// <param name="Session">The session that asked, or null when it is not known.</param>
public sealed record PendingQuestion(int Id, string Text, DateTimeOffset Asked, string? Session = null);
