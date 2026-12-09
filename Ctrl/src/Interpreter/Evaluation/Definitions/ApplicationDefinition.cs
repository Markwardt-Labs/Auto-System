namespace Markwardt.ControlScript;

/// <summary>
/// The <c>application</c> metadata of the entry file, with every property evaluated.
/// </summary>
internal sealed record ApplicationDefinition : Definition
{
    /// <inheritdoc />
    public override string KindName => "Application";

    /// <summary>
    /// Gets the declaration.
    /// </summary>
    public required ApplicationSyntax Syntax { get; init; }

    /// <summary>
    /// Gets every evaluated property by name.
    /// </summary>
    public required IReadOnlyDictionary<string, ScriptValue> Values { get; init; }

    /// <summary>
    /// Gets the display name, or <see langword="null" /> to use the file name.
    /// </summary>
    public string? DisplayName => Values.GetValueOrDefault("Name") is StringValue text ? text.Text : null;

    /// <summary>
    /// Gets the description.
    /// </summary>
    public string? Description => Values.GetValueOrDefault("Description") is StringValue text ? text.Text : null;

    /// <summary>
    /// Gets whether starting the file again reloads the running instance.
    /// </summary>
    public bool Singleton => Flag("Singleton");

    /// <summary>
    /// Gets whether the instance keeps running without windows, timers or tasks.
    /// </summary>
    public bool KeepAlive => Flag("KeepAlive");

    /// <summary>
    /// Gets whether other scripts may call this instance's functions.
    /// </summary>
    public bool Callable => Flag("Callable");

    /// <summary>
    /// Gets whether other files may share this application's storage.
    /// </summary>
    public bool SharedStorage => Flag("SharedStorage");

    /// <summary>
    /// Gets the declared permissions, or <see langword="null" /> when the property is absent.
    /// </summary>
    public IReadOnlyList<EnumerationMember>? Permissions => Values.GetValueOrDefault("Permissions") is ListValue list ? [.. list.Items.OfType<EnumerationMember>()] : null;

    /// <summary>
    /// Gets the data store key prefixes, or <see langword="null" /> when absent.
    /// </summary>
    public IReadOnlyList<string>? StorePaths => Texts("StorePaths");

    /// <summary>
    /// Gets the folders file access is limited to, or <see langword="null" /> when absent.
    /// </summary>
    public IReadOnlyList<string>? Paths => Texts("Paths");

    /// <summary>
    /// Gets the memory limit in bytes, or <see langword="null" />.
    /// </summary>
    public long? MaximumMemory => Values.GetValueOrDefault("MaximumMemory") is IntegerValue integer ? integer.Value : null;

    private bool Flag(string name)
        => Values.GetValueOrDefault(name) is BooleanValue { Value: true };

    private IReadOnlyList<string>? Texts(string name)
        => Values.GetValueOrDefault(name) is ListValue list ? [.. list.Items.OfType<StringValue>().Select(item => item.Text)] : null;
}
