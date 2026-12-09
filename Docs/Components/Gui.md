# GUI core

The GUI core turns a scene tree into pixels and answers questions about it. It is independent of the language and of any window: it takes plain data in, produces a Skia bitmap or a text outline out, and never references SDL (the platform component does). That is what lets the same code run in a real window, in the offscreen backend and in golden-image tests.

## Scene

The scene is a retained tree of nodes that holds no script values. A node has a key (its identity among siblings), a widget kind, an optional name, text, tooltip, a bag of widget properties, its own style properties, state blocks and part blocks, the named styles applied to it, interaction flags (hovered, pressed, focused, selected, enabled, visible) and, after layout, its frame, window-space bounds and computed style. Scroll offsets and the extent of scrollable content also live on the node.

The scene is edited from the scripts' side and consumed on the UI thread, so the types in between are plain records and enumerations (colors, lengths, insets, shadows, gradients, easing). Any change to a node marks it and its ancestors dirty, which is what the window controller checks to decide whether layout must run again. A reconciler can merge a freshly built tree into a live one by key and kind: matching nodes copy their content and keep identity (so focus, scroll offset and hover state survive), new keys are added, missing ones removed and order fixed, and the result counts what changed. The UI runtime does not need it for ordinary updates, because it builds the tree once and then edits nodes in place through bindings.

Canvas drawing is recorded as a command list on the node rather than executed, so scripts never touch Skia, and a recorded list can be replayed on any surface.

## Style resolution

Styling is resolved per node into a computed style with a fixed layering, lowest to highest:

1. the widget's built-in defaults (derived from theme tokens and metrics),
2. defaults inherited from a host widget for internal items (the rows of a list or table, the items of a menu, tab panels),
3. type styles in cascade order: the theme chain (extended themes first), the application, then the window or component scopes from the outermost inward,
4. named styles listed on the node, in order,
5. the node's own properties.

State blocks (hover, pressed, focused, disabled, selected) are applied on top in a fixed order, and the distinction between built-in and authored layers matters: authored state blocks win over every authored base property, so a style's `Hover` beats the node's own plain property, while built-in state styling never overrides something the author set. Parts (the thumb of a slider, the arrow of a dropdown) resolve the same way into separate computed styles, with their own states, so a style can restyle a part without knowing how the widget is drawn. The part catalog lists which parts each widget has and is shared with the analyzer, which reports a part block that names no part.

Text properties (color, font family, size, weight, style, line height, alignment, letter spacing, decoration) inherit down the tree and everything else does not. Resolution is a top-down walk that writes the computed style on every node; it is repeated, never patched, when the scene, the styles or the theme change. A theme manager holds the active theme, loads its font files and re-resolves every attached tree when it changes. Themes are token sets that may extend another theme, so overriding one color derives a new theme rather than copying one.

## Layout

Layout is a measure and arrange pair per node kind, selected by a small table: rows and columns use one flexbox implementation shared with windows and scroll views, and stacks, grids, splitters, tab views, lists, tables, menus, leaf widgets (text, images, inputs) and no-layout nodes each have their own algorithm. A layout context provides the services algorithms use (text measurement, image sizes, widget geometry such as scrollbar and title bar sizes, metrics) and a memo of measurements keyed by node and constraints, so a node measured several times during flex resolution is computed once per layout.

Sizes resolve from fixed lengths, percentages of the parent, content, minimum and maximum constraints and aspect ratio. The flex engine breaks children into lines when wrapping, distributes space by grow and shrink factors from the basis, then aligns on both axes, with gaps and margins counted explicitly. Absolutely positioned children are removed from the flow and arranged against their parent afterwards. Frames are relative to the parent; a final pass converts them to window-space bounds, and open context menus are laid out last as overlays positioned at the recorded pointer location. Text is broken into lines from measurements of the actual font runs, so layout depends on the fonts the system provides.

## Rendering

The renderer paints depth first in paint order (stack order, then tree order, with menu bars last). For each node it translates to the frame, applies opacity as a layer, paints the box (background, gradient, border, shadow, radii), then the widget content, then children clipped to the padding box where the node scrolls or hides overflow, then the chrome that draws above children (table headers and scroll bars); tab headers, splitter dividers, menus and canvas drawings are chrome painted before the children. Box, control, chrome, text and canvas painters are separate so a widget's look is changed in one place. The offscreen renderer is the headless entry point: resolve, lay out, paint onto a bitmap and optionally encode PNG, with a scale, a theme and a time value for animations, and optional window effects for undecorated transparent windows (shadow margin, or a flattened opaque window).

## Input helpers

A hit tester finds the topmost node at a point honoring paint order, clipping, tab headers, table headers and the chrome of undecorated windows, and returns the ancestor chain used for event bubbling. An interaction tracker turns pointer and keyboard input into the hover, pressed and focus flags the style cascade reads. A focus manager computes tab order (explicit tab indexes first, then tree order, skipping hidden, disabled and unplaced nodes) and wraps around.

## Inspection

The inspector describes a laid-out scene as plain records and prints a compact outline: one line per node with kind, name, text, bounds, flags and the properties that matter. Hidden and unplaced nodes are left out unless asked, text is cut with an ellipsis, and values of secret inputs are masked. The query helper finds nodes by name, by shown text (exact first, then containing), by predicate or by a path such as `Window/Column[0]/Button[2]`, and it is the one addressing scheme shared by tests, `ctrl input` and the UI runtime.
