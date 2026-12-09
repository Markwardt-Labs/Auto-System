namespace Markwardt.ControlScript;

/// <summary>
/// Finds the symbol a name or qualified name such as <c>TodoItem.Done</c> refers to in an analyzed module.
/// </summary>
internal interface ISymbolLocator
{
    /// <summary>
    /// Finds a symbol declared by a module.
    /// </summary>
    /// <param name="module">The analyzed module.</param>
    /// <param name="path">A top-level name, optionally followed by a record field, enumeration member, named node or parameter.</param>
    /// <returns>The symbol, or null when the module declares nothing by that name.</returns>
    Symbol? Locate(ModuleInfo module, string path);

    /// <summary>
    /// Suggests the names closest to one that was not found.
    /// </summary>
    /// <param name="module">The analyzed module.</param>
    /// <param name="path">The name that was not found.</param>
    /// <returns>Up to three candidate paths.</returns>
    IReadOnlyList<string> Suggest(ModuleInfo module, string path);
}

/// <inheritdoc />
internal sealed class SymbolLocator : ISymbolLocator
{
    /// <inheritdoc />
    public Symbol? Locate(ModuleInfo module, string path)
    {
        string[] parts = path.Split('.');
        Symbol? current = module.TopLevel.GetValueOrDefault(parts[0]);
        if (current is null || current.Kind == SymbolKind.Import || current.Module != module.Path)
        {
            return null;
        }

        for (int index = 1; index < parts.Length && current is not null; index++)
        {
            current = current.Members.GetValueOrDefault(parts[index]);
        }

        return current;
    }

    /// <inheritdoc />
    public IReadOnlyList<string> Suggest(ModuleInfo module, string path)
    {
        string[] parts = path.Split('.');
        if (parts.Length > 1 && Locate(module, string.Join('.', parts[..^1])) is { } owner)
        {
            return [.. owner.Members.Keys.Nearest(parts[^1]).Select(name => $"{string.Join('.', parts[..^1])}.{name}")];
        }

        return [.. module.TopLevel.Values.Where(symbol => symbol.Kind != SymbolKind.Import && symbol.Module == module.Path).Select(symbol => symbol.Name).Nearest(parts[0])];
    }
}
