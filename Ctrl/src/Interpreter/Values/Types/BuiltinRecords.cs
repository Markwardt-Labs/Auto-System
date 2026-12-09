namespace Markwardt.ControlScript;

/// <summary>
/// The records returned by the pure part of the library, defined as data like script records.
/// </summary>
internal static class BuiltinRecords
{
    /// <summary>
    /// The breakdown of an instant returned by <c>Time.Now</c> and <c>Time.Parts</c>.
    /// </summary>
    public static readonly RecordType TimeParts = new("TimeParts",
    [
        Field("Year", "Integer"),
        Field("Month", "Integer"),
        Field("Day", "Integer"),
        Field("Hour", "Integer"),
        Field("Minute", "Integer"),
        Field("Second", "Integer"),
        Field("Millisecond", "Integer"),
        new RecordField { Name = "Weekday", Type = ScriptType.ForEnumeration(BuiltinEnumerations.Weekday) },
    ]);

    /// <summary>
    /// The result of <c>Url.Parse</c>.
    /// </summary>
    public static readonly RecordType UrlParts = new("UrlParts",
    [
        new RecordField { Name = "Scheme", Type = Nullable("String"), Default = () => NullValue.Instance },
        new RecordField { Name = "Host", Type = Nullable("String"), Default = () => NullValue.Instance },
        new RecordField { Name = "Port", Type = Nullable("Integer"), Default = () => NullValue.Instance },
        new RecordField { Name = "UserName", Type = Nullable("String"), Default = () => NullValue.Instance },
        new RecordField { Name = "Path", Type = ScriptType.FromName("String")!, Default = () => StringValue.Empty },
        new RecordField { Name = "Query", Type = ScriptType.FromName("Map")!, Default = () => new MapValue() },
        new RecordField { Name = "Fragment", Type = Nullable("String"), Default = () => NullValue.Instance },
    ]);

    /// <summary>
    /// An element of a parsed Xml document.
    /// </summary>
    public static readonly RecordType XmlElement = new("XmlElement",
    [
        Field("Name", "String"),
        new RecordField { Name = "Attributes", Type = ScriptType.FromName("Map")!, Default = () => new MapValue() },
        new RecordField { Name = "Text", Type = ScriptType.FromName("String")!, Default = () => StringValue.Empty },
        new RecordField { Name = "Children", Type = ScriptType.ListOf(ScriptType.ForRecord("XmlElement", () => XmlElement!)), Default = () => new ListValue() },
    ]);

    /// <summary>
    /// A match returned by <c>RegularExpression.Find</c>.
    /// </summary>
    public static readonly RecordType RegularExpressionMatch = new("RegularExpressionMatch",
    [
        Field("Text", "String"),
        Field("Index", "Integer"),
        Field("Groups", "List"),
        Field("NamedGroups", "Map"),
    ]);

    /// <summary>
    /// Gets every record defined here.
    /// </summary>
    public static IReadOnlyList<RecordType> All { get; } = [TimeParts, UrlParts, XmlElement, RegularExpressionMatch];

    private static RecordField Field(string name, string type)
        => new() { Name = name, Type = ScriptType.FromName(type)! };

    private static ScriptType Nullable(string type)
        => ScriptType.NullableOf(ScriptType.FromName(type)!);
}
