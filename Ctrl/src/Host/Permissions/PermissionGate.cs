namespace Markwardt.ControlScript;

/// <summary>
/// The check every host function consults before it touches the machine.
/// </summary>
internal interface IPermissionGate
{
    /// <summary>
    /// Gets the grant being enforced.
    /// </summary>
    PermissionGrant Grant { get; }

    /// <summary>
    /// Tells whether a permission is granted.
    /// </summary>
    /// <param name="permission">A member name of <c>Permission</c>.</param>
    /// <returns>Whether the instance holds it.</returns>
    bool Has(string permission);

    /// <summary>
    /// Requires a permission.
    /// </summary>
    /// <param name="permission">A member name of <c>Permission</c>.</param>
    /// <param name="operation">What the caller is doing, for the message.</param>
    /// <exception cref="ScriptException">A <c>PermissionError</c> naming the permission.</exception>
    void Require(string permission, string operation);

    /// <summary>
    /// Requires everything reading a path needs: <c>ReadFiles</c>, the <c>Paths</c> scope, and <c>Shell</c> for protected locations.
    /// </summary>
    /// <param name="absolutePath">A normalized absolute path.</param>
    /// <param name="operation">What the caller is doing, for the message.</param>
    /// <exception cref="ScriptException">A <c>PermissionError</c> naming the missing permission.</exception>
    void RequireRead(string absolutePath, string operation);

    /// <summary>
    /// Requires everything writing a path needs: <c>WriteFiles</c>, the <c>Paths</c> scope, <c>Shell</c> for protected locations and <c>RunScripts</c> for <c>.ctrl</c> files.
    /// </summary>
    /// <param name="absolutePath">A normalized absolute path.</param>
    /// <param name="operation">What the caller is doing, for the message.</param>
    /// <param name="followFinalLink">Whether a symbolic link in the last component is followed (a write) or acted on itself (a removal or move).</param>
    /// <exception cref="ScriptException">A <c>PermissionError</c> naming the missing permission.</exception>
    void RequireWrite(string absolutePath, string operation, bool followFinalLink = true);

    /// <summary>
    /// Tells whether the data store key is reachable under <c>StorePaths</c> and the private area rules.
    /// </summary>
    /// <param name="key">The store key.</param>
    /// <returns>Whether the key is in scope.</returns>
    bool IsStoreKeyInScope(string key);

    /// <summary>
    /// Requires <c>ReadStore</c> or <c>WriteStore</c> and that the key is in scope.
    /// </summary>
    /// <param name="key">The store key.</param>
    /// <param name="write">Whether the access is a write.</param>
    /// <exception cref="ScriptException">A <c>PermissionError</c>.</exception>
    void RequireStoreKey(string key, bool write);

    /// <summary>
    /// Requires <c>ReadStore</c> or <c>WriteStore</c> and that a prefix overlaps the scope; the caller then filters keys with <see cref="IsStoreKeyInScope(string)"/>.
    /// </summary>
    /// <param name="prefix">The key prefix.</param>
    /// <param name="write">Whether the access is a write.</param>
    /// <exception cref="ScriptException">A <c>PermissionError</c>.</exception>
    void RequireStorePrefix(string prefix, bool write);
}

/// <summary>
/// The default gate, enforcing a <see cref="PermissionGrant"/>.
/// </summary>
/// <param name="grant">The grant.</param>
/// <param name="protectedLocations">The protected location rules.</param>
/// <param name="paths">Resolves symbolic links.</param>
internal sealed class PermissionGate(PermissionGrant grant, IProtectedLocations protectedLocations, IPathContext paths) : IPermissionGate
{
    private static string Normalize(string path)
        => path.Length > 1 ? path.TrimEnd('/') : path;

    private readonly Lazy<List<string>> scopes = new(() => [.. (grant.Paths ?? []).Select(path => paths.ResolveSymbolicLinks(Normalize(Path.GetFullPath(path, paths.WorkingDirectory))))]);

    /// <inheritdoc />
    public PermissionGrant Grant { get; } = grant;

    private ScriptException Denied(string permission, string operation)
        => ScriptException.PermissionError($"{operation} needs the {permission} permission", MapValue.Of([new("Permission", permission)]));

    private bool Covers(string folder, string path)
        => folder == "/" || path == folder || path.StartsWith(folder + "/", StringComparison.Ordinal);

    private void RequireScope(string resolved, string operation)
    {
        if (Grant.Paths is not null && !scopes.Value.Exists(scope => Covers(scope, resolved)))
        {
            throw ScriptException.PermissionError($"{operation} is outside the folders this application may use (Paths)", MapValue.Of([new("Permission", "Paths")]));
        }
    }

    private List<string> Forms(string absolutePath, bool followFinalLink)
    {
        string lexical = Normalize(absolutePath);
        if (followFinalLink)
        {
            return [lexical, Normalize(paths.ResolveSymbolicLinks(lexical))];
        }

        string parent = Path.GetDirectoryName(lexical) ?? "/";
        return [lexical, Normalize(Path.Combine(paths.ResolveSymbolicLinks(parent), Path.GetFileName(lexical)))];
    }

    private bool StoreCovers(string scope, string key)
    {
        string trimmed = scope.Trim('/');
        return trimmed.Length == 0 || key == trimmed || key.StartsWith(trimmed + "/", StringComparison.Ordinal);
    }

    /// <inheritdoc />
    public bool Has(string permission)
        => !Grant.Denied.Contains(permission)
            && (Grant.Ceiling is null || Grant.Ceiling.Contains(permission))
            && (Grant.Permissions is null || Grant.Permissions.Contains(permission));

    /// <inheritdoc />
    public void Require(string permission, string operation)
    {
        if (!Has(permission))
        {
            throw Denied(permission, operation);
        }
    }

    /// <inheritdoc />
    public void RequireRead(string absolutePath, string operation)
    {
        Require("ReadFiles", $"{operation} '{absolutePath}'");
        List<string> forms = Forms(absolutePath, true);
        foreach (string form in forms)
        {
            foreach (string extra in protectedLocations.RequiredForRead(form))
            {
                Require(extra, $"{operation} the protected location '{form}'");
            }
        }

        RequireScope(forms[^1], $"{operation} '{absolutePath}'");
    }

    /// <inheritdoc />
    public void RequireWrite(string absolutePath, string operation, bool followFinalLink = true)
    {
        Require("WriteFiles", $"{operation} '{absolutePath}'");
        List<string> forms = Forms(absolutePath, followFinalLink);
        foreach (string form in forms)
        {
            foreach (string extra in protectedLocations.RequiredForWrite(form))
            {
                Require(extra, $"{operation} the protected location '{form}'");
            }
        }

        RequireScope(forms[^1], $"{operation} '{absolutePath}'");
    }

    /// <inheritdoc />
    public bool IsStoreKeyInScope(string key)
    {
        if (!key.StartsWith("app/", StringComparison.Ordinal))
        {
            return Grant.StorePaths is null || Grant.StorePaths.Any(scope => StoreCovers(scope, key));
        }

        string own = $"app/{Grant.ApplicationName}";
        bool isOwn = Grant.ApplicationName.Length > 0 && (key == own || key.StartsWith(own + "/", StringComparison.Ordinal));
        bool isNamed = Grant.StorePaths?.Any(scope => scope.Trim('/').StartsWith("app", StringComparison.Ordinal) && StoreCovers(scope, key)) == true;
        return isOwn || isNamed;
    }

    /// <inheritdoc />
    public void RequireStoreKey(string key, bool write)
    {
        Require(write ? "WriteStore" : "ReadStore", $"{(write ? "Writing" : "Reading")} the data store key '{key}'");
        if (!IsStoreKeyInScope(key))
        {
            throw ScriptException.PermissionError($"The data store key '{key}' is outside the StorePaths of this application", MapValue.Of([new("Permission", "StorePaths")]));
        }
    }

    /// <inheritdoc />
    public void RequireStorePrefix(string prefix, bool write)
    {
        Require(write ? "WriteStore" : "ReadStore", $"{(write ? "Writing" : "Reading")} the data store prefix '{prefix}'");
        string trimmed = prefix.Trim('/');
        bool overlaps = Grant.StorePaths is null || Grant.StorePaths.Any(scope =>
        {
            string scoped = scope.Trim('/');
            return scoped.Length == 0 || trimmed.Length == 0 || StoreCovers(scope, trimmed) || scoped.StartsWith(trimmed, StringComparison.Ordinal);
        });
        if (!overlaps)
        {
            throw ScriptException.PermissionError($"The data store prefix '{prefix}' is outside the StorePaths of this application", MapValue.Of([new("Permission", "StorePaths")]));
        }
    }
}
