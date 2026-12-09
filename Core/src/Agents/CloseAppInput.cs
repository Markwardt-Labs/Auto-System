namespace Markwardt.AutoSystem;

/// <summary>Input of the close_app tool.</summary>
/// <param name="Id">The application's identifier from launch_app or list_apps.</param>
public sealed record CloseAppInput(int Id);
