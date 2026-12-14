namespace Markwardt.AutoSystem;

/// <summary>Reads and writes one JSON document, atomically.</summary>
/// <typeparam name="T">The document type.</typeparam>
/// <param name="path">The file.</param>
public sealed class JsonFileStore<T>(string path)
    where T : class, new()
{
    private readonly JsonSerializerOptions options = new() { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
    private readonly SemaphoreSlim gate = new(1, 1);
    private readonly SemaphoreSlim changing = new(1, 1);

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

    /// <summary>Changes the document while no other store of this file, in this or another program, changes it.</summary>
    /// <param name="change">Changes the loaded document and tells whether it has to be written.</param>
    /// <param name="cancellation">Cancels the change.</param>
    /// <returns>Whether the document was written.</returns>
    public async Task<bool> Update(Func<T, bool> change, CancellationToken cancellation = default)
    {
        await changing.WaitAsync(cancellation);
        try
        {
            await using FileStream held = await Lock(cancellation);
            T value = await Load(cancellation);
            if (!change(value))
            {
                return false;
            }

            await Save(value, cancellation);
            return true;
        }
        finally
        {
            changing.Release();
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
            string temporary = $"{path}.{Environment.ProcessId}.tmp";
            FileStreamOptions created = new() { Mode = FileMode.Create, Access = FileAccess.Write };
            if (!OperatingSystem.IsWindows())
            {
                created.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
            }

            await using (FileStream stream = new(temporary, created))
            {
                await JsonSerializer.SerializeAsync(stream, value, options, cancellation);
            }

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

    // An exclusively opened file is a lock that other programs honour and that a killed program lets go of.
    private async Task<FileStream> Lock(CancellationToken cancellation = default)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        while (true)
        {
            try
            {
                return new FileStream(path + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            }
            catch (IOException)
            {
                await Task.Delay(10, cancellation);
            }
        }
    }
}
