namespace Markwardt.ControlScript.Tests;

public sealed class RuntimeFoldersTests
{
    [Fact]
    public void XdgVariablesWinAndDefaultsFollowTheHome()
    {
        SystemRuntimeFolders set = new(name => new Dictionary<string, string> { ["HOME"] = "/h", ["XDG_CONFIG_HOME"] = "/cfg/", ["XDG_DATA_HOME"] = "/data", ["XDG_STATE_HOME"] = "/state", ["XDG_CACHE_HOME"] = "/cache", ["XDG_RUNTIME_DIR"] = "/run/u" }.GetValueOrDefault(name));
        Assert.Equal("/h", set.HomeDirectory);
        Assert.Equal("/cfg", set.ConfigurationHome);
        Assert.Equal(["/cfg/ctrl", "/state/ctrl", "/data/ctrl", "/run/u/ctrl"], set.RuntimeDirectories);
        SystemRuntimeFolders defaults = new(name => name == "HOME" ? "/h" : null);
        Assert.Equal("/h/.config", defaults.ConfigurationHome);
        Assert.Equal("/h/.local/share", defaults.DataHome);
        Assert.Equal("/h/.local/state", defaults.StateHome);
        Assert.Equal("/h/.cache", defaults.CacheHome);
        SystemRuntimeFolders relative = new(name => name == "HOME" ? "/h" : name == "XDG_DATA_HOME" ? "relative/dir" : null);
        Assert.Equal("/h/.local/share", relative.DataHome);
    }

    [Fact]
    public void TrustedDirectoriesComeFromTheConfigurationFile()
    {
        using TemporaryFolder folder = new();
        folder.Write("config/ctrl/config.json", "{\"trustedDirs\": [{\"path\": \"/a/b\", \"maximumPermissions\": [\"Network\"]}, {\"path\": \"/c\"}, {\"nope\": 1}], \"theme\": \"dark\"}");
        SystemRuntimeFolders folders = new(name => name == "XDG_CONFIG_HOME" ? folder.Combine("config") : name == "HOME" ? folder.Path : null);
        Assert.Equal(["/a/b", "/c"], folders.TrustedDirectories);
        folder.Write("config/ctrl/config.json", "{ broken");
        Assert.Empty(folders.TrustedDirectories);
        File.Delete(folder.Combine("config", "ctrl", "config.json"));
        Assert.Empty(folders.TrustedDirectories);
    }

    [Fact]
    public void StorePathsNameTheStoreFileByRuntimeAndSanitizeApplicationFolders()
    {
        using TemporaryFolder folder = new();
        SystemRuntimeFolders folders = new(name => new Dictionary<string, string> { ["HOME"] = folder.Path, ["XDG_DATA_HOME"] = folder.Combine("d"), ["XDG_CACHE_HOME"] = folder.Combine("c"), ["XDG_CONFIG_HOME"] = folder.Combine("g") }.GetValueOrDefault(name));
        Assert.Equal(folder.Combine("d", "ctrl", "store", "agent.db"), new StorePaths(folders, "agent").StoreFile);
        Assert.Equal(folder.Combine("d", "ctrl", "store", "default.db"), new StorePaths(folders).StoreFile);
        StorePaths paths = new(folders);
        Assert.Equal(folder.Combine("d", "My_App"), paths.DataDirectory("My App"));
        Assert.True(Directory.Exists(folder.Combine("d", "My_App")));
        foreach (string bad in new[] { "", ".hidden", "ctrl", "autostart", ".." })
        {
            V.Throws("ValueError", () => paths.CacheDirectory(bad));
        }
    }
}
