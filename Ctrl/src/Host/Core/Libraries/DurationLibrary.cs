namespace Markwardt.ControlScript;

/// <summary>
/// The members of <c>Duration</c>, plus the other small value types (<c>Error</c>, enumeration members, records, <c>Range</c> and <c>Percent</c>).
/// </summary>
internal sealed class DurationLibrary : IBuiltinLibrary
{
    /// <inheritdoc />
    public void Register(IBuiltinRegistry registry)
    {
        foreach ((string name, string unit) in new[] { ("ToMilliseconds", "millisecond"), ("ToSeconds", "second"), ("ToMinutes", "minute"), ("ToHours", "hour"), ("ToDays", "day") })
        {
            registry.Method("Duration", $"{name}()", $"The length as a float number of {unit}s.", arguments => arguments.Self<DurationValue>().In(unit));
        }

        registry.Property("Percent", "Ratio", "The ratio, so 0.5 for 50%.", value => new FloatValue(((PercentValue)value).Ratio));
        registry.Property("Range", "Length", "The number of values of a closed range.", value => new IntegerValue(((RangeValue)value).Length));
        registry.Property("Error", "Kind", "The kind, a member of ErrorKind or of a script enumeration.", value => ((ErrorValue)value).Kind);
        registry.Property("Error", "Message", "The message.", value => new StringValue(((ErrorValue)value).Message));
        registry.Property("Error", "Data", "The attached data.", value => ((ErrorValue)value).Data);
        registry.Property("Error", "StackTrace", "The stack trace frames, filled when thrown.", value => ((ErrorValue)value).StackTrace);
        registry.Property("EnumerationMember", "Name", "The member name.", value => new StringValue(((EnumerationMember)value).Name));
        registry.Property("EnumerationMember", "Value", "The member value.", value => ((EnumerationMember)value).Value);
        registry.Method("Record", "With(**changes)", "A copy with changed fields, named by field.", arguments => arguments.Self<RecordValue>().With(arguments.ExtraNamed));
        registry.Method("Record", "ToMap(keyStyle: KeyStyle = KeyStyle.AsWritten)", "The fields as a map keyed in a key style.", arguments => arguments.Self<RecordValue>().ToMap(arguments.Member(0, BuiltinEnumerations.KeyStyle)));
        registry.Method("Record", "Clone()", "A shallow copy.", arguments => arguments.Self<RecordValue>().Clone());
    }
}
