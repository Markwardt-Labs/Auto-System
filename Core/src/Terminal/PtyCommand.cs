namespace Markwardt.AutoSystem;

/// <summary>How to start a program on a pseudo-terminal.</summary>
/// <param name="Command">The program.</param>
/// <param name="Arguments">The arguments.</param>
public sealed record PtyCommand(string Command, IReadOnlyList<string> Arguments);
