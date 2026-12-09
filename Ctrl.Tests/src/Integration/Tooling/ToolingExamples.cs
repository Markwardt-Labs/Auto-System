namespace Markwardt.ControlScript.Tests;

/// <summary>
/// Locates the example scripts of the repository.
/// </summary>
internal sealed class ToolingExamples
{
    private static string FindRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "AutoSystem.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("The repository root was not found");
    }

    public string Root { get; } = FindRoot();

    public string Directory => Path.Combine(Root, "Examples");

    public IReadOnlyList<string> Files => [.. System.IO.Directory.GetFiles(Directory, "*.ctrl", SearchOption.AllDirectories).Order(StringComparer.Ordinal)];

    public string SystemDirectory => Path.Combine(Root, "System");

    public IReadOnlyList<string> SystemFiles => [.. System.IO.Directory.GetFiles(SystemDirectory, "*.ctrl", SearchOption.AllDirectories).Order(StringComparer.Ordinal)];

    public string Relative(string file)
        => Path.GetRelativePath(Directory, file).Replace('\\', '/');
}
