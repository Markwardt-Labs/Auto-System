namespace Markwardt.ControlScript;

/// <summary>
/// The <c>StoreCollection</c> handle: a set of values kept under <c>name/</c> in the data store.
/// </summary>
/// <param name="name">The collection name, a valid store key.</param>
internal sealed class StoreCollectionValue(string name) : HandleValue
{
    /// <summary>
    /// Gets the collection name.
    /// </summary>
    public string Name { get; } = name;

    /// <inheritdoc />
    public override string TypeName => "StoreCollection";

    /// <summary>
    /// Gets the key prefix of the members.
    /// </summary>
    public string Prefix => Name + "/";

    /// <summary>
    /// Turns a member key as <c>Add</c> returns it, or a complete store key, into the complete store key.
    /// </summary>
    /// <param name="key">The member key.</param>
    /// <returns>The complete key.</returns>
    public string FullKey(string key)
        => key.StartsWith(Prefix, StringComparison.Ordinal) ? key : Prefix + key;

    /// <summary>
    /// Turns a complete store key into the member key.
    /// </summary>
    /// <param name="fullKey">The complete key.</param>
    /// <returns>The member key.</returns>
    public string MemberKey(string fullKey)
        => fullKey.StartsWith(Prefix, StringComparison.Ordinal) ? fullKey[Prefix.Length..] : fullKey;
}
