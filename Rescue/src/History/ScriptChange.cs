namespace Markwardt.AutoSystem.Rescue;

/// <summary>How a script differs from what the system shipped.</summary>
internal enum ScriptChange
{
    /// <summary>The script is the user's own.</summary>
    Added,

    /// <summary>A shipped script was edited.</summary>
    Changed,

    /// <summary>A shipped script is gone.</summary>
    Removed,
}
