namespace Markwardt.ControlScript.Tests;

public sealed class PermissionGateTests
{
    private readonly UnitHost host = new();

    [Fact]
    public void NoDeclarationAllowsEverythingNotDenied()
    {
        PermissionGate gate = host.Gate(new PermissionGrant { Denied = UnitHost.Set("Power") });
        Assert.True(gate.Has("Shell"));
        Assert.False(gate.Has("Power"));
        Assert.True(gate.Has("ReadStore"));
    }

    [Fact]
    public void DeclaredPermissionsAreTheOnlyOnesGranted()
    {
        PermissionGate gate = host.Gate(new PermissionGrant { Permissions = UnitHost.Set("ReadFiles", "Network") });
        Assert.True(gate.Has("ReadFiles"));
        Assert.False(gate.Has("WriteFiles"));
        ScriptException exception = V.Throws("PermissionError", () => gate.Require("Shell", "Starting a process"));
        Assert.Equal("Starting a process needs the Shell permission", exception.Message);
        V.Eq(V.S("Shell"), ((MapValue)exception.Error.Data).Get("Permission"));
    }

    [Fact]
    public void TheCeilingIntersectsWithDeclaredPermissionsAndAppliesAloneWhenNoneAreDeclared()
    {
        PermissionGate declared = host.Gate(new PermissionGrant { Permissions = UnitHost.Set("ReadFiles", "Shell"), Ceiling = UnitHost.Set("ReadFiles", "Network") });
        Assert.True(declared.Has("ReadFiles"));
        Assert.False(declared.Has("Shell"));
        Assert.False(declared.Has("Network"));
        PermissionGate alone = host.Gate(new PermissionGrant { Ceiling = UnitHost.Set("ReadFiles", "Network") });
        Assert.True(alone.Has("Network"));
        Assert.False(alone.Has("Shell"));
    }

    [Fact]
    public void DenialsWinOverEverything()
    {
        PermissionGate gate = host.Gate(new PermissionGrant { Permissions = UnitHost.Set("Power"), Denied = UnitHost.Set("Power") });
        Assert.False(gate.Has("Power"));
    }

    [Fact]
    public void ReadsNeedReadFilesAndTheExtraPermissionsOfProtectedLocations()
    {
        host.Locations.Setup(item => item.RequiredForRead("/home/user/.ssh/id")).Returns(["Shell"]);
        PermissionGate files = host.Gate(new PermissionGrant { Permissions = UnitHost.Set("ReadFiles") });
        files.RequireRead("/home/user/doc.txt", "Reading");
        ScriptException exception = V.Throws("PermissionError", () => files.RequireRead("/home/user/.ssh/id", "Reading"));
        Assert.Contains("Shell", exception.Message);
        PermissionGate shell = host.Gate(new PermissionGrant { Permissions = UnitHost.Set("ReadFiles", "Shell") });
        shell.RequireRead("/home/user/.ssh/id", "Reading");
        V.Throws("PermissionError", () => host.Gate(new PermissionGrant { Permissions = UnitHost.Set("WriteFiles") }).RequireRead("/x", "Reading"));
    }

    [Fact]
    public void WritesNeedWriteFilesAndEveryExtraPermission()
    {
        host.Locations.Setup(item => item.RequiredForWrite("/work/tool.ctrl")).Returns(["RunScripts"]);
        host.Locations.Setup(item => item.RequiredForWrite("/home/user/.bashrc")).Returns(["Shell"]);
        PermissionGate gate = host.Gate(new PermissionGrant { Permissions = UnitHost.Set("WriteFiles") });
        gate.RequireWrite("/work/a.txt", "Writing");
        Assert.Contains("RunScripts", V.Throws("PermissionError", () => gate.RequireWrite("/work/tool.ctrl", "Writing")).Message);
        Assert.Contains("Shell", V.Throws("PermissionError", () => gate.RequireWrite("/home/user/.bashrc", "Writing")).Message);
        host.Gate(new PermissionGrant { Permissions = UnitHost.Set("WriteFiles", "RunScripts") }).RequireWrite("/work/tool.ctrl", "Writing");
    }

    [Fact]
    public void ProtectedChecksSeeBothTheLexicalAndTheResolvedPath()
    {
        host.Paths.Setup(item => item.ResolveSymbolicLinks("/work/link")).Returns("/home/user/.bashrc");
        host.Locations.Setup(item => item.RequiredForWrite("/home/user/.bashrc")).Returns(["Shell"]);
        PermissionGate gate = host.Gate(new PermissionGrant { Permissions = UnitHost.Set("WriteFiles") });
        V.Throws("PermissionError", () => gate.RequireWrite("/work/link", "Writing"));
        gate.RequireWrite("/work/link", "Removing", false);
    }

    [Fact]
    public void PathsLimitAccessToTheResolvedFolders()
    {
        host.Paths.Setup(item => item.ResolveSymbolicLinks("/work/inside/escape")).Returns("/etc/passwd");
        PermissionGate gate = host.Gate(new PermissionGrant { Paths = ["/work/inside", "relative"] });
        gate.RequireRead("/work/inside", "Reading");
        gate.RequireRead("/work/inside/deeper/file", "Reading");
        gate.RequireWrite("/work/relative/file", "Writing");
        Assert.Contains("Paths", V.Throws("PermissionError", () => gate.RequireRead("/work/inside2/file", "Reading")).Message);
        V.Throws("PermissionError", () => gate.RequireRead("/work/inside/escape", "Reading"));
        V.Throws("PermissionError", () => gate.RequireWrite("/etc/hosts", "Writing"));
        host.Gate(new PermissionGrant { Paths = ["/"] }).RequireRead("/anything", "Reading");
    }

    [Fact]
    public void StoreAccessNeedsThePermissionAndTheScope()
    {
        PermissionGate readOnly = host.Gate(new PermissionGrant { Permissions = UnitHost.Set("ReadStore"), StorePaths = ["settings", "ui/"] });
        readOnly.RequireStoreKey("settings", false);
        readOnly.RequireStoreKey("settings/theme", false);
        readOnly.RequireStoreKey("ui/theme", false);
        Assert.Contains("WriteStore", V.Throws("PermissionError", () => readOnly.RequireStoreKey("settings/theme", true)).Message);
        Assert.Contains("StorePaths", V.Throws("PermissionError", () => readOnly.RequireStoreKey("settingsX", false)).Message);
        V.Throws("PermissionError", () => readOnly.RequireStoreKey("other", false));
        readOnly.RequireStorePrefix("settings/", false);
        readOnly.RequireStorePrefix("", false);
        readOnly.RequireStorePrefix("set", false);
        V.Throws("PermissionError", () => readOnly.RequireStorePrefix("secrets/", false));
    }

    [Fact]
    public void ThePrivateAppAreaBelongsToItsApplication()
    {
        PermissionGate own = host.Gate(new PermissionGrant { ApplicationName = "Notes" });
        Assert.True(own.IsStoreKeyInScope("app/Notes/storage/x"));
        Assert.True(own.IsStoreKeyInScope("app/Notes"));
        Assert.False(own.IsStoreKeyInScope("app/NotesPlus/x"));
        Assert.False(own.IsStoreKeyInScope("app/Other/storage/x"));
        Assert.True(own.IsStoreKeyInScope("ui/theme"));
        PermissionGate named = host.Gate(new PermissionGrant { ApplicationName = "Notes", StorePaths = ["app/Other"] });
        Assert.True(named.IsStoreKeyInScope("app/Other/storage/x"));
        Assert.False(named.IsStoreKeyInScope("app/Third/storage/x"));
        Assert.True(named.IsStoreKeyInScope("app/Notes/storage/x"));
        Assert.False(host.Gate(new PermissionGrant { StorePaths = [""] }).IsStoreKeyInScope("app/Other/x"));
        Assert.False(host.Gate().IsStoreKeyInScope("app/Other/x"));
    }
}
