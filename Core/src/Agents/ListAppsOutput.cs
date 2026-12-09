namespace Markwardt.AutoSystem;

/// <summary>Output of the list_apps tool.</summary>
/// <param name="Apps">The applications started so far.</param>
public sealed record ListAppsOutput(LaunchedApp[] Apps);
