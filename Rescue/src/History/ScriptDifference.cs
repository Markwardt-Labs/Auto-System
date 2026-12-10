namespace Markwardt.AutoSystem.Rescue;

/// <summary>A script that is not as the system shipped it.</summary>
/// <param name="Script">The script, relative to the scripts folder.</param>
/// <param name="Change">How it differs.</param>
internal sealed record ScriptDifference(string Script, ScriptChange Change);
