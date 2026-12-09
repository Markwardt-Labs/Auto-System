namespace Markwardt.AutoSystem;

/// <summary>One setup step the agent carries out on a fresh machine.</summary>
/// <param name="Id">The step's identifier: its file name without extension.</param>
/// <param name="Title">The step's title: the first heading of its file.</param>
/// <param name="Body">The full text of the instruction.</param>
/// <param name="Seconds">The estimated duration, which weights the step in the percentage.</param>
/// <param name="File">The script to run directly, or null when the agent carries the step out from the text.</param>
public sealed record SetupInstruction(string Id, string Title, string Body, double Seconds = 60, string? File = null);
