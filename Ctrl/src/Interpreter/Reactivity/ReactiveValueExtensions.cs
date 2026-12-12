namespace Markwardt.ControlScript;

/// <summary>
/// Value comparisons used to decide whether a cell changed.
/// </summary>
internal static class ReactiveValueExtensions
{
    extension(ScriptValue? value)
    {
        /// <summary>
        /// Tells whether assigning <paramref name="other"/> over this value is a no-op: both are equal primitives of the same type. Lists, maps, sets and records always count as changed.
        /// </summary>
        /// <param name="other">The new value.</param>
        /// <returns>Whether the values are interchangeable.</returns>
        public bool IsSamePrimitive(ScriptValue? other)
            => value is not null && other is not null && value is not MutableValue && other is not MutableValue && value.TypeName == other.TypeName && value.ValueEquals(other);
    }

    extension(Slot value)
    {
        /// <summary>
        /// Tells whether assigning <paramref name="other"/> over this value is a no-op, as <see cref="ReactiveValueExtensions.IsSamePrimitive(ScriptValue?, ScriptValue?)"/> does, without boxing an integer, a number or a condition.
        /// </summary>
        /// <param name="other">The new value.</param>
        /// <returns>Whether the values are interchangeable.</returns>
        public bool IsSamePrimitive(Slot other)
            => value.IsPrimitive || other.IsPrimitive
                ? (value.IsInteger && other.IsInteger || value.IsNumber && other.IsNumber || value.IsCondition && other.IsCondition) && value.ValueEquals(other)
                : value.Value.IsSamePrimitive(other.Value);
    }
}
