# Terminal

A script gets a terminal in two layers: the host library (`Terminal.Open`, a `TerminalSession` handle) runs a program on a pseudo-terminal and keeps its screen, and the `TerminalView` component (`System/Lib/TerminalView.ctrl`) draws that screen on a canvas and turns input into session calls. Everything that needs a pseudo-terminal or an escape sequence parser is C#, the machine edge. Layout, drawing, selection and the clipboard are script, so an agent can change them on the fly. `System/Lib/Tmux.ctrl` is the script side of the persistent terminals: it lists, creates, renames and kills tmux sessions through `Process` and builds the command that `Terminal.Open` attaches with.

## Session

A session owns a `Terminal.Pty` connection and a `Terminal.Emulation` emulator (5000 lines of history). The emulator is single threaded, so one lock guards it. A background reader copies the output stream into the emulator and bumps a version counter on every chunk. A supervisor task waits for the process to exit, records the exit code, then gives the reader a short grace period to drain the last output before `IsRunning` turns false. Replies the emulator wants to send (cursor position reports and similar) are collected while the lock is held and sent after it is released.

Writing to a pseudo-terminal blocks while the program does not read, so nothing writes to it directly: script input and emulator replies go into one bounded queue that a dedicated thread drains. Otherwise a large paste to a busy program would freeze the instance, and a reply could deadlock the reader against a program that is itself blocked writing output.

`Wait` compares the version a caller last observed with the current one, so a change that happens between two calls is never lost, and the first call always sees a difference. Exit and `Close` wake waiters without bumping the version, which is why `Wait` returns `false` then and a view loop can stop on `IsRunning`.

The process is launched with the instance environment plus `TERM` and `COLORTERM`. Disposal kills the whole process tree, and the session is tracked in the instance's resources, so stopping the instance ends every terminal it opened.

## Snapshots

`Snapshot` turns the visible rows (history first, shifted by the scroll offset) into runs, so the script draws a few rectangles and strings per line rather than a cell grid. The builder resolves colors through a fixed palette (VS Code style ANSI colors, the xterm 6x6x6 cube and gray ramp, truecolor as is), applies inverse video and reverse screen, merges neighbouring cells with the same look, lets blank cells adopt a neighbour's look when that does not change what is seen, and drops blank default cells and trailing blanks. Wide characters get a run of their own so the view can place them by cell.

The scroll offset belongs to the session. While it is above zero, new output that scrolls the screen advances the offset by the same number of lines so the view stays on the same text; sending a key or a paste returns to the bottom. The alternate screen has no history, so `ScrollBack` does nothing there.

## Keys

`SendKey` encodes like xterm: the modifier parameter is 1 plus Shift 1, Alt 2, Ctrl 4, Super 8; cursor keys switch between `CSI` and `SS3` with the program's application cursor mode; Ctrl with a letter or punctuation gives the control code; Alt prefixes ESC; `F13` to `F24` are Shift `F1` to `F12`. Text supplied with the key wins over the character the key would produce, which is how layouts and input methods keep working.

## View

`TerminalView` measures one cell with `MeasureText` in the monospace font and records the measurement and the number of columns and rows that fit in a small map during `Draw`, because a draw handler may not assign. A pump task started from an effect loops on `session.Wait`, bumps a `version` state that `Draw` reads (the redraw trigger), and compares the recorded grid with the session: the first fit is applied at once, later ones only after the grid stayed the same for 150 milliseconds, so dragging a window edge does not send a resize per pixel. A zero-sized canvas records no grid.

Input flows two ways. Keys that do not type a character (cursor keys, Enter, Backspace, function keys, Ctrl, Alt or Super combinations) arrive as `KeyDown` and go to `SendKey` with their modifiers. Typed characters and input method commits arrive as `TextInput` and go to `SendKey` as text only, so they are never sent twice. The canvas declares that it accepts text, which makes the window controller start text input, capture `Tab` and drop the text of Ctrl combinations. An Alt combination is sent from `KeyDown`, and the text some platforms add for it is ignored for a short moment. `Composition` text is drawn underlined at the cursor.

Selection is by dragging over the visible rows and is cleared by output or typing. `Ctrl+Shift+C` copies the selected text with trailing blanks trimmed and `Ctrl+Shift+V` pastes through `Session.Paste`, both through `Desktop.Clipboard`. The wheel scrolls through `ScrollBack`.

Mouse reporting to programs, selection across scrolled history and links are not implemented.
