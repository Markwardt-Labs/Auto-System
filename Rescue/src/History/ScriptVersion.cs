namespace Markwardt.AutoSystem.Rescue;

/// <summary>One saved state of one script.</summary>
/// <param name="Script">The script, relative to the scripts folder.</param>
/// <param name="Time">When the state was saved.</param>
/// <param name="File">The saved copy, or the marker of a deletion.</param>
/// <param name="Deleted">Whether the script was found to be deleted.</param>
internal sealed record ScriptVersion(string Script, DateTimeOffset Time, string File, bool Deleted);
