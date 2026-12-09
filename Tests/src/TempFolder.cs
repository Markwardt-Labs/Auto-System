namespace Markwardt.AutoSystem.Tests;

/// <summary>A temporary folder deleted when disposed.</summary>
public sealed class TempFolder : IDisposable
{
    /// <summary>Creates the folder.</summary>
    public TempFolder()
    {
        Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "autosys-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path);
    }

    /// <summary>Gets the folder path.</summary>
    public string Path { get; }

    /// <summary>Combines a name with the folder path.</summary>
    /// <param name="name">The file or folder name.</param>
    public string File(string name)
        => System.IO.Path.Combine(Path, name);

    /// <inheritdoc />
    public void Dispose()
        => Directory.Delete(Path, recursive: true);
}
