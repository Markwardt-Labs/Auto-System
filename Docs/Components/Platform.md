# Platform and window controller

The platform layer is the only code that knows about SDL. Everything above it talks to two small interfaces, a platform (displays, clipboard, dialogs, window creation, event pumping) and a platform window, so a window can be a real desktop window or a bitmap in memory and nothing else changes.

## Platform contract

A platform window has a logical size and a scale (pixels per logical pixel), window state flags, a title and decoration settings, and a handful of commands: resize, limits, minimize, maximize, restore, focus, always on top, fullscreen, icon, cursor shape, text input start and stop, and the input method caret rectangle. It receives frames as bitmaps, copies them and shows them, and it raises one stream of typed events. The position is never given when creating a window, because the window system decides; this is also the part of the contract that works the same on X11 and Wayland.

Everything on a platform must be used from the thread that pumps its events. `PumpEvents` returns after delivering what is queued, or waits up to a timeout for one event; `Wake` interrupts a wait from another thread. This single-thread rule is why the UI thread owns the platform and scripts reach it only through posted work.

## SDL3 platform

The SDL platform initializes the video subsystem and throws a dedicated platform-unavailable exception, carrying SDL's message, when there is no display; window creation can throw the same exception. It keeps windows in a table by identifier and routes every SDL event to the window it belongs to. Frames are presented by copying the bitmap into SDL's window surface (CPU rendering): a surface is created over the Skia pixels, blitted without blending, and the window surface is updated. Windows ask for a high pixel density so the scale tracks the display's, and a scale change is delivered as an event and invalidates the scene.

A compositor that goes away takes the connection with it for good. SDL then keeps returning from its wait at once, so the SDL platform asks the Wayland connection for its error after pumping and, once there is one, stops calling SDL and reports itself lost. The window host raises that once and stops drawing, instances with windows stop with an error, and the next one that needs the display gets a new platform. On X11, Xlib ends the process itself.

Input is translated into the platform's own event records: pointer moves, buttons and wheel in logical pixels, keys through a key map into the platform's key enumeration with modifiers, text input and IME composition, focus, resize, expose, close requests and dropped files. Undecorated windows get their drag regions and resize borders through the system hit test callback, which asks the controller's hit handler to classify a point. Cursor shapes come from a cache of system cursors. File and folder choosers use SDL's asynchronous dialogs that complete while events are pumped, and message boxes block the UI thread until answered. The clipboard is the SDL clipboard.

SDL picks the X11 or Wayland driver from the environment. Display tests run on X11 under `xvfb-run`; the Wayland path is covered by tests that run the built `ctrl` against a headless `mutter` in a private session (own D-Bus without service activation, own home and runtime folders, no access to any real display) and read the daemon's protocol trace for toplevel surfaces, drawn frames and protocol errors. They are skipped where `mutter` or `dbus-daemon` is not installed. Input through the compositor, the clipboard and the native dialogs are not covered on Wayland.

## Events

Events are small immutable records, one per kind, and are the only thing the controller consumes, so the SDL window, the offscreen window and tests all speak the same language. Pointer and wheel positions are in logical pixels, never device pixels, so scripts and layout never see the scale. A button event carries the click count the platform counted, which is how double and triple clicks reach text selection and the double click event without the controller keeping its own timer. Key events carry the platform-neutral key enumeration, the modifiers and whether the key is repeating. Text input and composition are separate: committed text arrives as input, while an in-progress IME composition carries its text with the selected range, and is shown but not committed until the input method finishes. Resize, scale change, focus, expose, close request and file drop complete the set.

Events are delivered in order while the platform pumps, to a single handler per window, which is what keeps focus, hover and drag state consistent: a drag that starts on a press always sees the matching release.

## Offscreen platform

The offscreen platform exists so the same controller and runtime run with no display: under `ctrl test`, in named headless runtimes and in the test suite. Its windows are bitmaps that remember the last frame, the number of presents, the cursor shape and whether text input is active, and expose injection methods for pointer, buttons, wheel, keys, text, composition, focus, resize and drops that raise exactly the events the SDL window would. It can be told it lost its display. Its clipboard is a string and its dialogs are answered by a settable provider (the default declines: choosers cancel, messages answer with their first button). Its clock only moves when told, which makes animations, caret blink, tooltips and timers deterministic.

## Window controller

The controller connects one platform window to one scene and is where widget behavior that is not language semantics lives. It listens to window events and, for each, updates the interaction state, applies the built-in behavior, and reports a high-level event to an observer (the UI runtime implements it).

- **Pointer.** Hover and pressed state follow the pointer; a press starts a drag when it lands on a scroll bar, slider, splitter, title bar or window edge; a release over the node that was pressed is a click, and two quick clicks add a double click. Right clicks, wheel and move are reported with the innermost node, and the observer bubbles them.
- **Built-in widget behavior.** Scrolling by wheel and drag, slider and splitter dragging, check box and switch toggling, tab selection and tab order are done here and reported as a changed property, so a script handler only sees the result. Default key behavior covers Tab and Shift+Tab focus movement, Enter in an input, Enter or Space activating a button, Space toggling a check box or switch, and arrow keys stepping a slider.
- **Text editing.** A separate editor implements caret movement, selection, deletion, clipboard operations, word and line selection by repeated clicks and IME composition over the node's properties (value, caret, selection anchor, composition), honoring read-only, length limits and numeric input kinds. The controller starts and stops text input as focus enters and leaves a text widget and keeps the IME area at the caret.
- **Time.** `Tick` advances caret blink, the tooltip delay and animations from the platform clock and then renders, so a window with no events still animates.
- **Closing.** A close request goes to the observer, which may cancel it or defer it (for a confirmation window); otherwise the window is closed.

## Rendering loop

`Render` makes sure the scene is styled and laid out (only when something changed or the size did), then paints a full bitmap at the window scale and presents it, and returns whether a frame was shown. Painting is whole-frame on the CPU; there is no dirty region tracking or GPU path yet. A window is only repainted when its scene, interaction state, animation or an expose event asked for it, so idle windows cost no rendering.
