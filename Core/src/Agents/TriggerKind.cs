namespace Markwardt.AutoSystem;

/// <summary>What makes a standing request run.</summary>
public enum TriggerKind
{
    /// <summary>Again and again, a fixed time apart.</summary>
    Every,

    /// <summary>Once, after a time has passed since it was arranged or at a date and time, and then the request is gone: a reminder.</summary>
    Once,

    /// <summary>Once a day at a time.</summary>
    Daily,

    /// <summary>Once a week on a day at a time.</summary>
    Weekly,

    /// <summary>At each start of the computer.</summary>
    Boot,

    /// <summary>When a system service fails.</summary>
    ServiceFailed,

    /// <summary>When the free space of the disk falls below a percentage.</summary>
    DiskLow,

    /// <summary>When a drive is plugged in.</summary>
    DriveAdded,

    /// <summary>When a file or folder changes.</summary>
    FileChanges,
}
