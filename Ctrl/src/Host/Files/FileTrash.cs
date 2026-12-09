#pragma warning disable CA1416 // Unix file modes exist on Linux, the only platform the host layer runs on

namespace Markwardt.ControlScript;

/// <summary>
/// The desktop trash, as the freedesktop.org trash specification describes it.
/// </summary>
internal interface IFileTrash
{
    /// <summary>
    /// Moves a file or folder into the user's trash with a <c>.trashinfo</c> record so that it can be restored.
    /// </summary>
    /// <param name="path">The absolute path.</param>
    /// <returns>The path inside the trash.</returns>
    string Trash(string path);
}

/// <summary>
/// The home trash at <c>$XDG_DATA_HOME/Trash</c>.
/// </summary>
/// <param name="folders">The runtime folders.</param>
/// <param name="clock">The clock, for the deletion date.</param>
internal sealed class FileTrash(IRuntimeFolders folders, IClock clock) : IFileTrash
{
    private readonly UnixFileMode privateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;
    private readonly Lock gate = new();

    private string Encode(string path)
        => string.Join('/', path.Split('/').Select(Uri.EscapeDataString));

    private void MoveAcrossDevices(string source, string destination)
    {
        FileSystemInfo info = Directory.Exists(source) && new DirectoryInfo(source).LinkTarget is null ? new DirectoryInfo(source) : new FileInfo(source);
        if (info is DirectoryInfo directory)
        {
            Directory.CreateDirectory(destination);
            foreach (FileSystemInfo child in directory.EnumerateFileSystemInfos())
            {
                MoveAcrossDevices(child.FullName, Path.Combine(destination, child.Name));
            }

            directory.Delete();
            return;
        }

        if (info.LinkTarget is string target)
        {
            File.CreateSymbolicLink(destination, target);
            info.Delete();
            return;
        }

        File.Copy(source, destination);
        File.Delete(source);
    }

    /// <inheritdoc />
    public string Trash(string path)
    {
        string root = Path.Combine(folders.DataHome, "Trash");
        string files = Path.Combine(root, "files");
        string info = Path.Combine(root, "info");
        Directory.CreateDirectory(root, privateMode);
        Directory.CreateDirectory(files, privateMode);
        Directory.CreateDirectory(info, privateMode);
        string name = Path.GetFileName(path.TrimEnd('/'));
        lock (gate)
        {
            string candidate = name;
            int counter = 1;
            while (File.Exists(Path.Combine(info, candidate + ".trashinfo")) || Path.Exists(Path.Combine(files, candidate)) || new FileInfo(Path.Combine(files, candidate)).LinkTarget is not null)
            {
                counter++;
                candidate = $"{name}.{counter}";
            }

            string destination = Path.Combine(files, candidate);
            string record = $"[Trash Info]\nPath={Encode(path)}\nDeletionDate={clock.Now:yyyy-MM-dd'T'HH:mm:ss}\n";
            File.WriteAllText(Path.Combine(info, candidate + ".trashinfo"), record, new UTF8Encoding(false));
            try
            {
                if (Directory.Exists(path) && new DirectoryInfo(path).LinkTarget is null)
                {
                    Directory.Move(path, destination);
                }
                else
                {
                    File.Move(path, destination);
                }
            }
            catch (IOException) when (Path.Exists(path) || new FileInfo(path).LinkTarget is not null)
            {
                MoveAcrossDevices(path, destination);
            }
            catch
            {
                File.Delete(Path.Combine(info, candidate + ".trashinfo"));
                throw;
            }

            return destination;
        }
    }
}
