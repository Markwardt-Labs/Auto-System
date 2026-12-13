namespace Markwardt.ControlScript;

/// <summary>
/// What a member name means on a map.
/// </summary>
internal enum MapMember
{
    /// <summary>It has not been looked up.</summary>
    Unknown,

    /// <summary>The entry with that key.</summary>
    Entry,

    /// <summary>A built-in member of maps.</summary>
    BuiltIn,
}
