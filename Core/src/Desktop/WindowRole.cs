namespace Markwardt.AutoSystem;

/// <summary>The role a window plays: an ordinary application window, the shell's control screen, or the shell's overview.</summary>
public enum WindowRole
{
    /// <summary>An application window.</summary>
    Normal,

    /// <summary>The shell's always-maximized control window.</summary>
    Control,

    /// <summary>One of the shell's per-monitor overview windows.</summary>
    Overview,

    /// <summary>One of the shell's per-monitor agent query boxes.</summary>
    Query,

    /// <summary>The shell's overlay showing what the agents are doing.</summary>
    Activity,
}
