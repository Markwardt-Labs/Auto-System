# UI runtime

The UI runtime is the bridge between a script instance and the windows it shows. On the script side it evaluates window and component bodies and keeps the scene up to date from reactive bindings. On the UI side it feeds window events back to script handlers. The two halves share no mutable state: they exchange scene updates in one direction and scheduled tasks in the other.

## Composition

One UI runtime exists per instance and is built from the instance's program, scheduler, reactive graph, host context and a window host. It wires a node builder, window manager and registry, event dispatcher, theme service, dialogs, clipboard, notifier and inspector. Starting it initializes themes, attaches window entities so scripts can call `MainWindow.Open()`, and opens every window that is not `hidden`; stopping it closes all windows without running `Close` handlers and disposes the pieces.

## Node instantiation

Opening a window evaluates its definition: a window scope is created, its parameters become reactive states (so a window argument is observable), a `thisWindow` handle is declared and the body is built into a scene root. A build frame carries what the builder needs while descending: the window, the scope, name tracking and a lifetime that owns every binding, effect and node created for that part of the tree.

A body is processed in a fixed order: local functions are declared first so everything can call them, then states, derived values, variables and styles in source order, and effects are created last so they see all of it. Then the window's own items (properties, handlers, shortcuts, state blocks, part blocks) are applied and children are built.

A shortcut belongs to the node whose body it is written in; one written in a component or in a branch of node control flow is tied to that part's lifetime and stands for its root nodes. On a key press the observer picks among the matching shortcuts that are shown: the one around the focused node, else the most deeply nested, so a page's own keys win over the window's. A request to focus a node first applies the queued scene updates, because it often comes from the change that shows the node.

Children are built as segments rather than a flat list. A static element is one segment, and `if`, `match` and `for` are structural segments that rebuild or reconcile their own range when their condition or iterable changes. A child assembly concatenates segments in order and publishes the combined list to the scene when any segment changes. The `for` segment identifies items by key (the record `key` field, the value itself for strings, numbers and enumeration members, or the explicit key expression) and falls back to index, so a surviving item keeps its nodes, states and scene identity while its item and index cells are reassigned (the variables of a destructuring pattern are derived from the item cell, so they follow), and a removed item disposes its lifetime. Lists and tables are virtualized: only a realized range of rows exists as nodes, and the range follows scrolling.

## Components

A component usage splits its body. Declarations belong to the caller; child nodes and placeholders are unnamed slot content; `slot Name` blocks fill named slots; every other line, including a part block, applies to the root once the component is built. Which names are part blocks depends on the root widget, which the shared root rule gives before the body is built; the same rule decides whether the usage gets an automatic name and whether root lines are allowed at all. Slot content is built where the placeholder sits, but evaluates in the caller's scope and registers the caller's names; its lifetime is the placeholder's.

A component's type styles are added to each of its roots as it first appears, because control flow at the root can add roots later.

A component's root records the declaring module together with the component name, so `style for Kit.Card` matches only that component, not another with the same name.

Each component instance has its own name table, linked to the window's. The window also keeps a view of all component names, used only for window members naming nodes it does not declare, ordered by the tree; removing nodes clears them from every table. `Name[key]` input targets match the item key recorded on each node of repeated content.

## Build limits

Building a window runs without yielding, so nothing outside it (a stop request, the `MaximumMemory` check) can interrupt a component that contains itself; left alone it takes all the machine's memory. `BuildLimits` bounds it: component nesting depth, where slot content counts the depth of the place it is shown rather than where it was written (otherwise recursion through a slot would never get deeper), and the number of live widgets and component usages per window, released when the UI that holds them is removed. The element budget is what ends recursion that branches, which would explore far too many paths before the depth limit alone stopped it. A limit error is marked so that no node guard or `if` or `for` catches it on the way up: the build ends with one error instead of a placeholder for every sibling that would also fail.

## Style composition

A style with `extends` is flattened into an ordered rule list: each base's rules in order, then its own, every rule keeping the scope it was declared in. A rule reached twice through a shared ancestor stays only at its last place. Other rules for the same property are all kept and written in order, skipping `null`, so a `null` shows the value beneath even when a binding changes.

## Dialogs asked as functions

`Ask` opens a new window and waits on its completion, which `Close(result)` supplies; any other way of closing gives `null`. A hot reload moves the completion to the rebuilt window, so waiters survive it. Cancelling the waiting task force-closes the window, skipping `Close` handlers, so a handler cannot keep a window nobody waits for.

## Bindings

A property expression that is a constant is applied once. Anything else becomes a reactive binding in the instance graph. Its compute function evaluates the expression synchronously, with the property's expected type so shorthand resolves; its apply function records the script value on the node's behavior (what refs read) and posts the scene edit to the window's update queue. Failures are collected as window errors and logged, not thrown into the graph.

Each element is wrapped in a node guard. When one of its bindings fails, the guard replaces the element's nodes with a placeholder that carries the element's key and shows the message and source location. The built nodes stay alive behind it, so when the failing binding evaluates again without an error the element comes back as it was; the placeholder stays while any binding of the element still fails. A binding outside a guard reports to the window's notice bar instead.

A two-way binding (`<=>`) additionally registers a write-back for the property that assigns the user's value to the target expression in the node's scope, as an ordinary assignment, so the same rules (kinds, annotations, reactivity) apply. Properties map to the scene in a few ways (primary text, visibility, enabled, selected, tooltip, scroll offsets, styles, plain widget property bags) and scripted properties such as a window `Title` are stored as script values and applied through the window manager.

## Update queue and threads

Scene nodes are only touched on the UI thread. The update queue is the hand-off: scripts post closures, the window host drains them each loop iteration before rendering. Until a window is attached to a surface the queue is not attached and updates apply inline, which is how the initial tree is built. The UI thread abstraction also has an inline implementation for tests.

## Events

The window controller reports events on the UI thread to an observer, which turns them into events for scripts. It first handles built-in meaning that must be consistent regardless of script handlers (selecting list rows, sorting by a header, opening menus), writing user changes back through the write-back functions as scheduled tasks. Then the dispatcher collects the handlers registered on the node and, for the events that bubble, on its ancestors, and runs them as one scheduler task in order. A handler's parameters are matched by name against the event's fields (`event`, pointer position, key, text and so on), so a handler declares only what it needs. A handler that sets the event as stopped ends the chain, and an error in a handler is reported to the error sink with the handler name and window instead of failing the instance, and the window shows it in its notice bar. The bar is the last child of the window root and exists only while a notice is shown. Each notice has a dismiss button, and the same failure happening again while its notice is shown raises a count on that notice rather than adding a row. Every dispatched task enters the instance context first so host calls resolve to the right instance.

Window close is a request: the observer raises `Close` and waits for handlers, which may cancel it; a deferred close completes later through the same closer.

## Window host and registry

The window host owns the loop thread of a platform. Each iteration pumps events, runs work posted to the UI thread, drains each window's scene updates (invalidating the window when any applied), ticks the controllers, which render windows that changed, and refreshes canvases and virtualized rows; a real display waits for events briefly, a headless one sleeps on a signal. Platform windows and controllers are created on that thread, and a failure to create the platform is surfaced to the starter. Nothing is allowed to escape the loop, since that would end the process and every instance in it: each posted action, update drain and view is guarded on its own. A view's failure is recorded on its window and reported to its instance's scheduler, once per distinct failure, and a view that failed to render is retried with a growing delay (at once when its scene changes). Failures that belong to no window are logged. One host is shared by all instances of a kind (display or offscreen) and views are keyed by window instance. The host can also show a small runtime-owned prompt window built directly from scene nodes, because the platform has no text prompt.

The registry tracks the open windows of an instance and makes each one an activity of the scheduler, so an instance with a window is never idle. When the last window closes it tells the instance manager whether the instance should end, which depends on `KeepAlive`.

## Dialogs, themes, inspection

Dialogs and the clipboard call the platform on the UI thread, owned by the window the instance is using; the notifier is an interface: an instance gets the desktop's notification service client from the host, and an in-memory one is the default when none is supplied. The theme service builds theme and style entities into scene styles, tracks the active theme per instance and triggers re-resolution when it changes. The inspector gives the command line a view of a running instance: window list, outline, screenshots (the frame the window currently shows, or an offscreen render when the platform cannot read it back), and input actions (click, double click, right click, hover, type, key, scroll, focus, select, set value) that go through the same event path as real input and then wait for scripts and UI to settle before returning.
