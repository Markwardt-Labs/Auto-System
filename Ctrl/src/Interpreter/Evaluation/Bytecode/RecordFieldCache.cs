namespace Markwardt.ControlScript;

/// <summary>
/// The position a field had in the record type a place in compiled code saw last.
/// </summary>
/// <param name="Type">The record type.</param>
/// <param name="Index">The position of the field.</param>
internal sealed record RecordFieldCache(RecordType Type, int Index);
