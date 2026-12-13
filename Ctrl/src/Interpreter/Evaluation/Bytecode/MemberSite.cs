namespace Markwardt.ControlScript;

/// <summary>
/// A use of <c>.Name</c> in compiled code, which remembers what it found there so that the next use does not look it up by name. Each thing remembered is one reference or value, so code that runs on two
/// threads cannot see half of it.
/// </summary>
/// <param name="name">The member name.</param>
internal sealed class MemberSite(string name)
{
    /// <summary>
    /// Gets the member name.
    /// </summary>
    public string Name { get; } = name;

    /// <summary>
    /// Gets whether the name is <c>Length</c>, which lists and texts answer themselves.
    /// </summary>
    public bool IsLength { get; } = name == "Length";

    /// <summary>
    /// Gets or sets the field found in the record type seen last.
    /// </summary>
    public RecordFieldCache? Field { get; set; }

    /// <summary>
    /// Gets or sets the built-in property found last.
    /// </summary>
    public BuiltinProperty? Property { get; set; }

    /// <summary>
    /// Gets or sets whether the name reads an entry of a map because no built-in member of maps has it, or <see cref="MapMember.Unknown"/> before it was looked up.
    /// </summary>
    public MapMember OnMap { get; set; }
}
