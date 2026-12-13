namespace Markwardt.ControlScript;

/// <summary>
/// Names derived from an <c>application</c> entity.
/// </summary>
internal interface IApplicationNames
{
    /// <summary>
    /// Turns the application name, or the file name without its extension when there is no name, into the file-safe form that names its storage.
    /// </summary>
    /// <param name="application">The <c>Name</c> of the application, or <see langword="null" />.</param>
    /// <param name="file">The entry file.</param>
    /// <returns>The storage name: lowercase letters, digits, <c>.</c>, <c>_</c> and <c>-</c>.</returns>
    string StorageName(string? application, string file);
}

/// <inheritdoc />
internal sealed class ApplicationNames : IApplicationNames
{
    /// <inheritdoc />
    public string StorageName(string? application, string file)
    {
        string source = string.IsNullOrWhiteSpace(application) ? Path.GetFileNameWithoutExtension(file) : application;
        string safe = Regex.Replace(source.Trim().ToLowerInvariant(), "[^a-z0-9._-]+", "-").Trim('-', '.');
        return safe.Length == 0 ? "script" : safe;
    }
}
