namespace Markwardt.AutoSystem;

/// <summary>Input of the launch_app tool.</summary>
/// <param name="Name">A short display name.</param>
/// <param name="Command">The program to run, such as steam or gimp.</param>
/// <param name="Arguments">The program's arguments.</param>
public sealed record LaunchAppInput(string Name, string Command, string[]? Arguments = null);
