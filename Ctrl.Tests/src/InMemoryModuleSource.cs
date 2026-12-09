namespace Markwardt.ControlScript.Tests;

/// <summary>
/// A module source over an in-memory set of files that counts reads.
/// </summary>
internal sealed class InMemoryModuleSource : IModuleSource
{
    private readonly Dictionary<string, byte[]> files = new(StringComparer.Ordinal);

    public Dictionary<string, int> Reads { get; } = [];

    public InMemoryModuleSource Add(string path, string text)
    {
        files[path] = Encoding.UTF8.GetBytes(text);
        return this;
    }

    public InMemoryModuleSource AddBytes(string path, ReadOnlyMemory<byte> bytes)
    {
        files[path] = bytes.ToArray();
        return this;
    }

    public ValueTask<ReadOnlyMemory<byte>?> Read(string path, CancellationToken cancellation = default)
    {
        if (!files.TryGetValue(path, out byte[]? bytes))
        {
            return ValueTask.FromResult<ReadOnlyMemory<byte>?>(null);
        }

        Reads[path] = Reads.GetValueOrDefault(path) + 1;
        return ValueTask.FromResult<ReadOnlyMemory<byte>?>(bytes);
    }

    public ValueTask<bool> IsDirectory(string path, CancellationToken cancellation = default)
        => ValueTask.FromResult(files.Keys.Any(file => file.StartsWith(path.TrimEnd('/') + "/", StringComparison.Ordinal)));
}
