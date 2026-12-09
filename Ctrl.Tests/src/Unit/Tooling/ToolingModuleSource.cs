namespace Markwardt.ControlScript.Tests;

/// <summary>
/// An in-memory module source for the tooling tests that can list and replace its files.
/// </summary>
internal sealed class ToolingModuleSource : IModuleSource
{
    private readonly Dictionary<string, string> files = new(StringComparer.Ordinal);

    public IEnumerable<string> Paths => files.Keys;

    public ToolingModuleSource Add(string path, string text)
    {
        files[path] = text;
        return this;
    }

    public string Text(string path)
        => files[path];

    public ValueTask<ReadOnlyMemory<byte>?> Read(string path, CancellationToken cancellation = default)
    {
        if (!files.TryGetValue(path, out string? text))
        {
            return ValueTask.FromResult<ReadOnlyMemory<byte>?>(null);
        }

        return ValueTask.FromResult<ReadOnlyMemory<byte>?>(new ReadOnlyMemory<byte>(Encoding.UTF8.GetBytes(text)));
    }

    public ValueTask<bool> IsDirectory(string path, CancellationToken cancellation = default)
        => ValueTask.FromResult(files.Keys.Any(file => file.StartsWith(path.TrimEnd('/') + "/", StringComparison.Ordinal)));
}
