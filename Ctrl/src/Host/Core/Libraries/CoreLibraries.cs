namespace Markwardt.ControlScript;

/// <summary>
/// Registers every pure library (everything that needs no input or output beyond the injected abstractions).
/// </summary>
/// <param name="operations">The value operations.</param>
/// <param name="clock">The clock.</param>
/// <param name="output">Where <c>Print</c> writes.</param>
/// <param name="pathContext">The path context.</param>
internal sealed class CoreLibraries(IValueOperations operations, IClock clock, IOutput output, IPathContext pathContext) : IBuiltinLibrary
{
    /// <summary>
    /// Gets the libraries in registration order.
    /// </summary>
    public IReadOnlyList<IBuiltinLibrary> Libraries { get; } =
    [
        new GlobalLibrary(operations, output, clock),
        new StringLibrary(operations),
        new RegularExpressionLibrary(),
        new ListLibrary(operations),
        new MapLibrary(),
        new SetLibrary(operations),
        new BytesLibrary(operations),
        new ColorLibrary(),
        new DurationLibrary(),
        new MathLibrary(operations),
        new TimeLibrary(clock),
        new FormatLibrary(clock),
        new DataFormatLibrary(new JsonFormat(), new YamlFormat(), new TomlFormat(), new CsvFormat(), new XmlFormat()),
        new EncodingLibrary(),
        new PathLibrary(pathContext, new GlobMatcher()),
    ];

    /// <inheritdoc />
    public void Register(IBuiltinRegistry registry)
    {
        foreach (IBuiltinLibrary library in Libraries)
        {
            library.Register(registry);
        }
    }
}
