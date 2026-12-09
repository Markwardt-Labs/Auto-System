namespace Markwardt.AutoSystem;

/// <summary>How far one piece of the preparation got.</summary>
public enum PreparationState
{
    /// <summary>Not started.</summary>
    Pending,

    /// <summary>Running.</summary>
    Working,

    /// <summary>Finished.</summary>
    Done,

    /// <summary>Failed; it may still be retrying.</summary>
    Failed,
}
