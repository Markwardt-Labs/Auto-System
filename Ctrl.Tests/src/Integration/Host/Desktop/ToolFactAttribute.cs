namespace Markwardt.ControlScript.Tests;

public sealed class ToolFactAttribute : FactAttribute
{
    public ToolFactAttribute(params string[] tools)
    {
        string[] directories = (Environment.GetEnvironmentVariable("PATH") ?? string.Empty).Split(':', StringSplitOptions.RemoveEmptyEntries);
        string? missing = tools.FirstOrDefault(tool => !directories.Any(directory => File.Exists(Path.Combine(directory, tool))));
        if (missing is not null)
        {
            Skip = $"{missing} is not installed.";
        }
    }
}
