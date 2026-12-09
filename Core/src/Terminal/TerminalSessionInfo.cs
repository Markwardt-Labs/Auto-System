namespace Markwardt.AutoSystem;

/// <summary>A terminal session kept by tmux.</summary>
/// <param name="Name">The session name.</param>
/// <param name="Windows">The number of tmux windows in the session.</param>
/// <param name="Attached">Whether something is attached to it.</param>
/// <param name="Created">When the session was created.</param>
public sealed record TerminalSessionInfo(string Name, int Windows, bool Attached, DateTimeOffset Created);
