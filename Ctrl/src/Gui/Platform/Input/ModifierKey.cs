namespace Markwardt.ControlScript;

/// <summary>
/// The modifier keys held during an input event (the <c>ModifierKey</c> enumeration of the language), combined as flags.
/// </summary>
[Flags]
internal enum ModifierKey
{
    /// <summary>No modifier.</summary>
    None = 0,
    /// <summary>Control.</summary>
    Control = 1,
    /// <summary>Shift.</summary>
    Shift = 2,
    /// <summary>Alternate.</summary>
    Alternate = 4,
    /// <summary>Super.</summary>
    Super = 8,
}

/// <summary>
/// Helpers over <see cref="ModifierKey" /> flags.
/// </summary>
internal static class ModifierKeyExtensions
{
    extension(ModifierKey modifiers)
    {
        /// <summary>
        /// Lists the held modifiers as individual members, which is the form scripts see in <c>Modifiers</c>.
        /// </summary>
        /// <returns>The held modifiers in the order Control, Shift, Alternate, Super.</returns>
        public IReadOnlyList<ModifierKey> ToList()
            => [.. new[] { ModifierKey.Control, ModifierKey.Shift, ModifierKey.Alternate, ModifierKey.Super }.Where(modifier => modifiers.HasFlag(modifier))];
    }
}
