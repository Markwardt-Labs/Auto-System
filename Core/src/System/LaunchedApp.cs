namespace Markwardt.AutoSystem;

/// <summary>An application the shell started.</summary>
/// <param name="Id">The shell's identifier of the application.</param>
/// <param name="Name">The name given when it was launched.</param>
/// <param name="Command">The command line.</param>
/// <param name="Pid">The process id of the launched process.</param>
/// <param name="Running">Whether the process is still running.</param>
public sealed record LaunchedApp(int Id, string Name, string Command, int Pid, bool Running);
