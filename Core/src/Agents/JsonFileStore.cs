namespace Markwardt.AutoSystem;

/// <summary>Reads and writes one JSON document, atomically.</summary>
/// <typeparam name="T">The document type.</typeparam>
/// <param name="path">The file.</param>
public sealed class JsonFileStore<T>(string path)
    where T : class, new()
{
    private readonly JsonSerializerOptions options = new() { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
    private readonly SemaphoreSlim gate = new(1, 1);

    /// <summary>Loads the document, or a new one when the file is missing or unreadable.</summary>
    /// <param name="cancellation">Cancels the load.</param>
    public async Task<T> Load(CancellationToken cancellation = default)
    {
        await gate.WaitAsync(cancellation);
        try
        {
            if (!File.Exists(path))
            {
                return new T();
            }

            await using FileStream stream = File.OpenRead(path);
            return await JsonSerializer.DeserializeAsync<T>(stream, options, cancellation) ?? new T();
        }
        catch (JsonException)
        {
            return new T();
        }
        finally
        {
            gate.Release();
        }
    }

    /// <summary>Writes the document, restricting the file to the owner.</summary>
    /// <param name="value">The document.</param>
    /// <param name="cancellation">Cancels the save.</param>
    public async Task Save(T value, CancellationToken cancellation = default)
    {
        await gate.WaitAsync(cancellation);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            string temporary = path + ".tmp";
            await File.WriteAllTextAsync(temporary, JsonSerializer.Serialize(value, options), cancellation);
            if (!OperatingSystem.IsWindows())
            {
                File.SetUnixFileMode(temporary, UnixFileMode.UserRead | UnixFileMode.UserWrite);
            }

            File.Move(temporary, path, overwrite: true);
        }
        finally
        {
            gate.Release();
        }
    }
}
