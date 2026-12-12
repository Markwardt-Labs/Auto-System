namespace Markwardt.ControlScript;

/// <summary>
/// The <c>Storage</c> namespace: the private <c>app/&lt;name&gt;/storage/</c> area of the data store of the calling application, and its data, cache and configuration folders. It needs no permission.
/// </summary>
/// <param name="accessor">Finds the calling instance.</param>
/// <param name="access">The store access.</param>
/// <param name="keys">The key rules.</param>
/// <param name="paths">The application folders.</param>
internal sealed class StorageLibrary(IInstanceContextAccessor accessor, IStoreAccess access, IStoreKeys keys, IStorePaths paths) : IBuiltinLibrary
{
    private string Application()
    {
        string name = accessor.Current.Permissions.Grant.ApplicationName;
        return name.Length == 0 || !keys.IsSegment(name) ? throw ScriptException.ValueError("Storage needs an application entity with a Name made of letters, digits, '.', '_' or '-'") : name;
    }

    private string Prefix()
        => $"app/{Application()}/storage/";

    private string KeyOf(string key)
    {
        string full = Prefix() + key;
        keys.ValidateKey(full);
        return full;
    }

    /// <inheritdoc />
    public void Register(IBuiltinRegistry registry)
    {
        string owner = "Storage";
        registry.FunctionTaskSlot(owner, "Get(key, default = null)", "The stored value, or the default.", async (arguments, cancellation) => await access.Get(KeyOf(arguments.Text(0)), cancellation) ?? arguments[1], true);
        registry.FunctionTaskSlot(owner, "Set(key, value)", "Stores a Json-serializable value.", async (arguments, cancellation) =>
        {
            await access.Set(KeyOf(arguments.Text(0)), arguments[1], accessor.Current.Name, cancellation);
            return NullValue.Instance;
        }, true);
        registry.FunctionTaskSlot(owner, "Remove(key)", "Removes a key and returns whether it existed.", async (arguments, cancellation) => await access.Remove(KeyOf(arguments.Text(0)), accessor.Current.Name, cancellation), true);
        registry.FunctionTaskSlot(owner, "Keys()", "The stored keys, sorted.", async (_, cancellation) =>
        {
            string prefix = Prefix();
            return ListValue.Of((await access.Keys(prefix, cancellation)).Select(key => (ScriptValue)key[prefix.Length..]));
        }, true);
        registry.FunctionSlot(owner, "DataDirectory()", "The application's own folder under the user's data location.", _ => paths.DataDirectory(Application()));
        registry.FunctionSlot(owner, "CacheDirectory()", "The application's own folder under the user's cache location.", _ => paths.CacheDirectory(Application()));
        registry.FunctionSlot(owner, "ConfigurationDirectory()", "The application's own folder under the user's configuration location.", _ => paths.ConfigurationDirectory(Application()));
    }
}
