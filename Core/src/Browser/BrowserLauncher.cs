namespace Markwardt.AutoSystem;

/// <summary>Opens the browser for the shell's own purposes.</summary>
public interface IBrowserLauncher
{
    /// <summary>Opens an address in a window with no toolbar, tabs or address bar, just the page and the compositor's title bar to close it, with a throwaway profile that carries the sign-in extension, so nothing of an earlier sign-in is reused or kept. Used for signing in.</summary>
    /// <param name="url">The address.</param>
    LaunchedApp OpenIsolated(string url);

    /// <summary>Tells whether a window opened by this launcher is still running, which it is not once the user closed it.</summary>
    /// <param name="app">The application returned by <see cref="OpenIsolated" />.</param>
    bool IsOpen(LaunchedApp app);

    /// <summary>Ends a window opened by this launcher.</summary>
    /// <param name="app">The application returned by <see cref="OpenIsolated" />.</param>
    /// <param name="cancellation">Cancels the call.</param>
    Task Close(LaunchedApp app, CancellationToken cancellation = default);
}

/// <inheritdoc />
public sealed class BrowserLauncher(IAppLauncher launcher, string extensionDirectory = "/usr/share/auto-system/firefox-signin") : IBrowserLauncher
{
    private string Script
        => """
            d=$(mktemp -d /tmp/auto-system-signin-XXXXXX)
            mkdir -p "$d/extensions" "$d/chrome"
            cp -r "$2" "$d/extensions/signin@auto-system"
            cp "$2/userChrome.css" "$d/chrome/userChrome.css"
            printf '%s\n' 'user_pref("xpinstall.signatures.required", false);' 'user_pref("extensions.autoDisableScopes", 0);' 'user_pref("extensions.enabledScopes", 5);' 'user_pref("datareporting.policy.dataSubmissionEnabled", false);' 'user_pref("toolkit.legacyUserProfileCustomizations.stylesheets", true);' 'user_pref("browser.tabs.inTitlebar", 0);' 'user_pref("ui.systemUsesDarkTheme", 1);' 'user_pref("browser.theme.toolbar-theme", 0);' 'user_pref("layout.css.prefers-color-scheme.content-override", 0);' 'user_pref("browser.shell.checkDefaultBrowser", false);' 'user_pref("browser.warnOnQuit", false);' 'user_pref("browser.warnOnQuitShortcut", false);' > "$d/user.js"
            mkdir -p "$d/config/gtk-3.0"
            printf '%s\n' '[Settings]' 'gtk-decoration-layout=:close' 'gtk-application-prefer-dark-theme=1' > "$d/config/gtk-3.0/settings.ini"
            export XDG_CONFIG_HOME="$d/config" MOZ_APP_REMOTINGNAME=auto-system-signin
            exec firefox --no-remote --new-instance --class auto-system-signin --profile "$d" "$1"
            """;

    /// <inheritdoc />
    public LaunchedApp OpenIsolated(string url)
        => launcher.Launch("Sign in", "sh", ["-c", Script, "sh", url, extensionDirectory]);

    /// <inheritdoc />
    public bool IsOpen(LaunchedApp app)
        => launcher.List().Any(a => a.Id == app.Id && a.Running);

    /// <inheritdoc />
    public async Task Close(LaunchedApp app, CancellationToken cancellation = default)
        => await launcher.Close(app.Id, cancellation);
}
