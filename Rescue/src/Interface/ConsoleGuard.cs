namespace Markwardt.AutoSystem.Rescue;

/// <summary>Keeps someone who walks up to the text console out, with the password that unlocks the screen.</summary>
internal interface IConsoleGuard
{
    /// <summary>Gets a value indicating whether a password was set.</summary>
    bool Guarded { get; }

    /// <summary>Gets a value indicating whether another virtual terminal is shown than the one of the app.</summary>
    bool Away { get; }

    /// <summary>Checks an attempt at the password.</summary>
    /// <param name="attempt">What was typed.</param>
    bool Check(string attempt);
}

/// <inheritdoc />
internal sealed class ConsoleGuard(ILockPassword password, string terminal, string activeFile = "/sys/class/tty/tty0/active") : IConsoleGuard
{
    /// <inheritdoc />
    public bool Guarded => password.IsSet;

    /// <inheritdoc />
    public bool Away => File.Exists(activeFile) && File.ReadAllText(activeFile).Trim() != terminal;

    /// <inheritdoc />
    public bool Check(string attempt)
        => password.Check(attempt);
}
