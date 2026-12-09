namespace Markwardt.ControlScript;

/// <summary>
/// The methods and properties of <c>Bytes</c>.
/// </summary>
/// <param name="operations">The value operations.</param>
internal sealed class BytesLibrary(IValueOperations operations) : IBuiltinLibrary
{
    private readonly string type = "Bytes";

    /// <inheritdoc />
    public void Register(IBuiltinRegistry registry)
    {
        registry.Property(type, "Length", "The number of bytes.", value => new IntegerValue(((BytesValue)value).Length));
        registry.Method(type, "Slice(start, end = null)", "A new Bytes; the same as indexing with a range.", arguments => operations.Index(arguments.Receiver, new RangeValue(arguments.Integer(0), arguments.OptionalInteger(1), false)));
        registry.Method(type, "ToText()", "Decodes as UTF-8; invalid data throws ValueError.", arguments =>
        {
            try
            {
                return new StringValue(new UTF8Encoding(false, true).GetString(arguments.Self<BytesValue>().Data.Span));
            }
            catch (DecoderFallbackException)
            {
                throw ScriptException.ValueError("The bytes are not valid UTF-8");
            }
        });
        registry.Method(type, "ToBase64()", "Encodes as Base64.", arguments => Convert.ToBase64String(arguments.Self<BytesValue>().Data.Span));
    }
}
