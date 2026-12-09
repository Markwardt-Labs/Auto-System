namespace Markwardt.AutoSystem;

/// <summary>Installs the browser from Debian.</summary>
public interface IBrowserInstaller
{
    /// <summary>Gets the options the installer works with.</summary>
    BrowserInstallOptions Options { get; }

    /// <summary>Tells whether the browser is installed.</summary>
    bool IsInstalled { get; }

    /// <summary>Installs the browser package with apt.</summary>
    /// <param name="onLine">Receives progress lines.</param>
    /// <param name="cancellation">Cancels the install.</param>
    Task Install(Action<string> onLine, CancellationToken cancellation = default);
}

/// <inheritdoc />
public sealed class BrowserInstaller(IProcessRunner runner, BrowserInstallOptions options) : IBrowserInstaller
{
    /// <inheritdoc />
    public BrowserInstallOptions Options { get; } = options;

    /// <inheritdoc />
    public bool IsInstalled
        => File.Exists(Options.CommandPath);

    /// <inheritdoc />
    public async Task Install(Action<string> onLine, CancellationToken cancellation = default)
    {
        onLine("Finishing any interrupted package work.");
        await Privileged(onLine, cancellation, "env", "DEBIAN_FRONTEND=noninteractive", "dpkg", "--configure", "-a", "--force-confold");
        onLine("Updating the package lists.");
        await Privileged(onLine, cancellation, "env", "DEBIAN_FRONTEND=noninteractive", "apt-get", "-o", "DPkg::Lock::Timeout=600", "update");
        onLine($"Installing {Options.Package}.");
        await Privileged(onLine, cancellation, "env", "DEBIAN_FRONTEND=noninteractive", "apt-get", "-o", "DPkg::Lock::Timeout=600", "install", "-y", "--no-install-recommends", Options.Package);
        if (!IsInstalled)
        {
            throw new InvalidOperationException($"{Options.Package} was installed but {Options.CommandPath} is missing.");
        }

        onLine("The browser is ready.");
    }

    private async Task Privileged(Action<string> onLine, CancellationToken cancellation, string file, params string[] arguments)
    {
        ProcessResult result = Options.Elevate.Count > 0
            ? await runner.Run(Options.Elevate[0], [.. Options.Elevate.Skip(1), file, .. arguments], new ProcessOptions { OnLine = onLine }, cancellation)
            : await runner.Run(file, arguments, new ProcessOptions { OnLine = onLine }, cancellation);
        if (!result.Succeeded)
        {
            throw new InvalidOperationException($"{file} failed: {result.Error.Trim()}");
        }
    }
}
