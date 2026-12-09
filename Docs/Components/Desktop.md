# Desktop, D-Bus and accessibility

The `Desktop`, `Dbus` and `Accessibility` libraries reach outside the runtime into the user's session. They share one set of services (a D-Bus client, a session probe and the tool runner) created once per runtime, and each call asks the calling instance's permission gate first and the session's capabilities second.

## Capability probe

Linux desktops differ too much for a script to assume anything, so the runtime probes the session once, on first use, and keeps the result. The probe reads the session kind (`Wayland`, `X11` or `Headless`, from `XDG_SESSION_TYPE`, `WAYLAND_DISPLAY` and `DISPLAY`) and the desktop environment (from `XDG_CURRENT_DESKTOP` and `DESKTOP_SESSION`), asks the session bus which services exist, and builds a set of capabilities with a reason for each one that is missing. A call that needs a missing capability throws `UnsupportedError` carrying the capability and that reason, for example which tool is not installed, so a script or an agent learns what to fix. A bus that does not answer within three seconds disables the bus-based capabilities with that reason instead of blocking.

Five capabilities (`ListWindows`, `ControlWindows`, `SendInput`, `CaptureScreen`, `GlobalHotkeys`) depend on the session kind and live behind one backend interface. The others are independent of it: `Notifications` (the service owns its bus name or is activatable), `TrayIcon` (a StatusNotifierItem host is registered), `Clipboard` (any session but headless), `DoNotDisturb` (a usable mechanism exists) and `Accessibility` (the AT-SPI registry answers). Library code never branches on the session kind, only on capabilities.

## Auto System backend

In an Auto System session (the compositor's control socket exists and answers `hello`) the backend is the compositor itself, through `CompositorLink`, and it implements all five capabilities: windows and their control from `list_windows` and the window commands, keys, text, pointer and wheel from the `inject_*` commands, screenshots from `screenshot`, and global hotkeys from `grab_hotkey`, which the compositor reports as `hotkey` events to the grabbing connection only. The session is detected from the socket before the Wayland and X11 checks, so a script written for another desktop runs unchanged here. The `Compositor` namespace exposes the same socket directly, and the typed wrappers the shell uses are `System/Lib/Auto.ctrl`.

The X11 and Wayland backends remain because the runtime is also used on other desktops during development, and because the display tests of the runtime itself run on X11 under `xvfb-run`.

## X11 backend

The X11 backend drives standard tools through the process runner: no shell, a fixed list of inherited variables (display, session and locale), a 20 second timeout and an output cap. The tools are used because they are widely installed and each one maps to a capability, so a missing tool removes exactly that capability with a message naming it.

- `wmctrl` lists and controls windows, and `xprop` adds what `wmctrl` lacks: window state, class, window type and the active window. Desktop and dock windows are left out. Window identifiers are normalized to hexadecimal. Listing and control also need an EWMH window manager, which the probe detects through `xprop`.
- `xdotool` synthesizes keys, text, pointer movement, clicks and wheel steps (wheel buttons 4 to 7), and minimizes windows. Text is typed in chunks and click counts and wheel steps are clamped.
- Screenshots use the first of `maim`, `scrot` or `import`, with the window or region translated to each tool's geometry syntax. Displays come from `xrandr`, with `xwininfo` as a fallback for the root window.
- Global hotkeys cannot be built from a command line tool, because the program must stay connected and receive events. They use a small set of `libX11` functions loaded at run time: one thread owns a display connection, grabs each combination once for every Caps Lock and Num Lock variant, and polls for key events. A grab that another client already holds is detected through the Xlib error handler and reported when registering.
- `wmctrl` reports a process id of 0 for windows without `_NET_WM_PID`, so `ProcessId` is 0 there and such a window is never treated as this runtime's own.

## Wayland backend

Wayland deliberately denies the rest, so the backend implements only the screenshot portal: it calls `org.freedesktop.portal.Screenshot` non-interactively, waits for the `Response` signal (up to two minutes, because the desktop may ask the user), maps a refusal to `PermissionError` and crops regions in process. It captures the whole desktop only, so a window screenshot is `UnsupportedError`. The other four capabilities report why they are missing. The remote-desktop and global-shortcuts portals and compositor window protocols are not implemented.

## D-Bus client

The runtime has its own client: a wire codec, a Unix socket connection with `EXTERNAL` authentication by user id, and a reader loop that matches replies to calls and queues signals. Calls share one connection per bus and reconnect once if it dropped. A subscription gets its own connection and match rule, closed when the subscription ends.

It replaces `busctl` for two reasons. A command line client reports an error as text, while scripts need the D-Bus error name (`org.freedesktop.DBus.Error.ServiceUnknown`), which `ProcessError` carries as `ErrorName`. And launching a tool per call is slow and would make `Shell` a precondition of `Dbus`. The session bus is found from `DBUS_SESSION_BUS_ADDRESS` or the runtime directory, and an `Address:` form lets the AT-SPI bus use the same transport.

Arguments are converted by introspection: the object is introspected (cached for 20 seconds), the method's input signature is taken from it, and script values are coerced to those types, with variants wrapped where the signature asks. An explicit signature overrides this for objects that cannot be introspected. Replies are converted back to plain script values.

### Shell policy

`Dbus` alone must not be a way to run programs or read secrets, so a policy adds the `Shell` requirement. Everything on the system bus needs it, as do session services that start programs or hold credentials (systemd, login manager, package managers, Flatpak, secret services, the desktop shell and session managers and the portal backends), the portal interfaces for remote desktop, global shortcuts, input capture, secrets and Flatpak, and the bus members that change how the bus behaves. A call to a unique name such as `:1.42` is resolved to the well-known names that connection owns, so a name cannot be used to dodge the list. A signal subscription with no service filter drops signals from such senders unless the instance holds `Shell`.

## Accessibility backend

The AT-SPI backend asks the session bus for the accessibility bus address, then talks to applications over it through the same client. Applications are the children of the registry root, and this runtime's own process is excluded by the connection's process id, so scripts cannot read the approval dialog. `Find` walks breadth first from every application or a given element, bounded to 4000 nodes and 30 levels so a huge tree cannot hang a call, and returns the first match or all of them. An element is a bus name and an object path, so it can go stale: when the application or object is gone, a call on it fails with `NotFoundError`. Password fields are recognized by role and report no text.

## Launching applications

`Desktop.Applications` reads `.desktop` entries from the XDG data directories, with localized names, and hides entries that are hidden, marked `NoDisplay`, restricted to another desktop or whose `TryExec` program is missing. The list is cached for five seconds. A script launches an entry by identifier only. The `Exec` line is parsed into an argument vector following the specification (quoting, `%c`, `%k`, `%i`, and the file and URL field codes dropped), resolved against `PATH`, and passed as positional parameters to a fixed wrapper script whose only job is to detach the child. No script-supplied text is ever interpreted by a shell. Entries marked `Terminal` run inside the first available terminal emulator, and entries that only offer D-Bus activation use `org.freedesktop.Application.Activate`. Matching a window back to an entry uses the window class, the entry's startup class and the program name.

## Notifications and do not disturb

`Desktop.Notify` calls `org.freedesktop.Notifications.Notify` with the urgency as a hint and no actions. Do not disturb has no common API, so the runtime uses what the desktop offers: `gsettings` on GNOME, `dunstctl` or `makoctl`, or on KDE the notification service's inhibit call (the KDE path is untested). Turning it off only releases an inhibition this runtime took, and reports `UnsupportedError` when another application turned it on.
