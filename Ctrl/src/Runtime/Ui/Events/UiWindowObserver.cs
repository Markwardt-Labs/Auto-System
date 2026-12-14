namespace Markwardt.ControlScript;

/// <summary>
/// Receives the UI events of one window on the UI thread and hands them to the scripts: raises <c>Click</c>, <c>Change</c> and the rest on the node handlers as scheduler tasks, writes user changes back through two-way bindings, runs shortcuts, selects list and table rows, sorts tables, and turns close requests into the window's <c>Close</c> handlers.
/// </summary>
/// <param name="window">The window instance.</param>
/// <param name="dispatcher">Dispatches the Ui events.</param>
/// <param name="closer">Closes the windows.</param>
/// <param name="fields">Reads the Ui event fields.</param>
/// <param name="converter">Converts scene values.</param>
/// <param name="geometry">The widget geometry.</param>
internal sealed class UiWindowObserver(IWindowInstance window, IUiEventDispatcher dispatcher, IWindowCloser closer, IUiEventFields fields, ISceneValueConverter converter, IWidgetGeometry geometry) : IWindowObserver
{
    /// <summary>
    /// Creates observers for windows.
    /// </summary>
    internal interface IFactory
    {
        /// <summary>
        /// Creates the observer of a window.
        /// </summary>
        /// <param name="window">The window.</param>
        /// <returns>The observer.</returns>
        IWindowObserver Create(IWindowInstance window);
    }

    /// <summary>
    /// The default factory.
    /// </summary>
    /// <param name="dispatcher">Dispatches the Ui events.</param>
    /// <param name="closer">Closes the windows.</param>
    /// <param name="fields">Reads the Ui event fields.</param>
    /// <param name="converter">Converts scene values.</param>
    /// <param name="geometry">The widget geometry.</param>
    internal sealed class Factory(IUiEventDispatcher dispatcher, IWindowCloser closer, IUiEventFields fields, ISceneValueConverter converter, IWidgetGeometry geometry) : IFactory
    {
        /// <inheritdoc />
        public IWindowObserver Create(IWindowInstance window)
            => new UiWindowObserver(window, dispatcher, closer, fields, converter, geometry);
    }

    /// <inheritdoc />
    public void Press(SceneNode node, UiPointerArgs args)
        => dispatcher.Raise(window, node, "Press", fields.Pointer(args));

    /// <inheritdoc />
    public void Release(SceneNode node, UiPointerArgs args)
        => dispatcher.Raise(window, node, "Release", fields.Pointer(args));

    /// <inheritdoc />
    public void Click(SceneNode node, UiPointerArgs args)
    {
        CloseContextMenusOutside(node);
        HandleStructure(node, args);
        dispatcher.Raise(window, node, "Click", fields.Pointer(args));
    }

    /// <inheritdoc />
    public void DoubleClick(SceneNode node, UiPointerArgs args)
        => dispatcher.Raise(window, node, "DoubleClick", fields.Pointer(args));

    /// <inheritdoc />
    public void RightClick(SceneNode node, UiPointerArgs args)
    {
        OpenContextMenu(node, args);
        dispatcher.Raise(window, node, "RightClick", fields.Pointer(args));
    }

    /// <inheritdoc />
    public void PointerMove(SceneNode node, UiPointerArgs args)
        => dispatcher.Raise(window, node, "PointerMove", fields.Pointer(args));

    /// <inheritdoc />
    public void PointerEnter(SceneNode node, UiPointerArgs args)
        => dispatcher.Raise(window, node, "PointerEnter", fields.Pointer(args));

    /// <inheritdoc />
    public void PointerLeave(SceneNode node, UiPointerArgs args)
        => dispatcher.Raise(window, node, "PointerLeave", fields.Pointer(args));

    /// <inheritdoc />
    public bool Wheel(SceneNode node, UiWheelArgs args)
    {
        dispatcher.Raise(window, node, "Wheel", fields.Wheel(args));
        return false;
    }

    /// <inheritdoc />
    public bool KeyDown(SceneNode node, UiKeyArgs args)
    {
        if (args.Key == Key.Escape && window.Root.Descendants().Any(candidate => candidate.Kind == SceneWidgetKind.ContextMenu && candidate.Properties.Get("Open", false)))
        {
            CloseContextMenusOutside(null);
            return true;
        }

        if (FindShortcut(node, args) is { } shortcut)
        {
            dispatcher.Start($"shortcut {args.Key}", window, async token => await shortcut.Action.Invoke(CallArguments.Empty, token));
            return true;
        }

        dispatcher.Raise(window, node, "KeyDown", fields.Key(args));
        return false;
    }

    // The shortcut around the focused node wins, then the most deeply nested one, then the first declared.
    private ShortcutBinding? FindShortcut(SceneNode focused, UiKeyArgs args)
    {
        HashSet<SceneNode> around = new(ReferenceEqualityComparer.Instance);
        // Nothing is focused when the key goes to the window root, which is then around nothing in particular.
        for (SceneNode? current = ReferenceEquals(focused, window.Root) ? null : focused; current is not null; current = current.Parent)
        {
            around.Add(current);
        }

        ShortcutBinding? best = null;
        (bool Focused, int Depth) rank = default;
        foreach (ShortcutBinding shortcut in window.Shortcuts)
        {
            if (shortcut.Key != args.Key || shortcut.Modifiers != args.Modifiers || !shortcut.Owner.Enabled)
            {
                continue;
            }

            foreach (SceneNode anchor in shortcut.Anchors?.Invoke() ?? [shortcut.Owner])
            {
                (bool Focused, int Depth) candidate = (around.Contains(anchor), Depth(anchor));
                if (IsShown(anchor) && (best is null || candidate.CompareTo(rank) > 0))
                {
                    (best, rank) = (shortcut, candidate);
                }
            }
        }

        return best;
    }

    private int Depth(SceneNode node)
    {
        int depth = 0;
        for (SceneNode? current = node.Parent; current is not null; current = current.Parent)
        {
            depth++;
        }

        return depth;
    }

    // Menus and their items are laid out only while open, yet their keys work all the time.
    private bool IsShown(SceneNode node)
    {
        for (SceneNode? current = node; current is not null; current = current.Parent)
        {
            bool menu = current.Kind is SceneWidgetKind.MenuBar or SceneWidgetKind.Menu or SceneWidgetKind.MenuItem or SceneWidgetKind.ContextMenu;
            if (!current.Visible || (current.Parent is not null && !menu && !current.IsLaidOut))
            {
                return false;
            }
        }

        return true;
    }

    /// <inheritdoc />
    public void KeyUp(SceneNode node, UiKeyArgs args)
        => dispatcher.Raise(window, node, "KeyUp", fields.Key(args));

    /// <inheritdoc />
    public void TextInput(SceneNode node, string text)
    {
        if (node.AcceptsText)
        {
            dispatcher.Raise(window, node, "TextInput", fields.Single("Text", new TextValue(text)));
        }
    }

    /// <inheritdoc />
    public void Composition(SceneNode node, string text)
        => dispatcher.Raise(window, node, "Composition", fields.Single("Text", new TextValue(text)));

    /// <inheritdoc />
    public void Changed(SceneNode node, string property, object? value)
    {
        NodeBehavior? behavior = window.FindBehavior(node);
        ScriptValue changed = converter.FromScene(value);
        if (behavior is null)
        {
            return;
        }

        if (node.Kind == SceneWidgetKind.Dropdown && property == "SelectedIndex" && behavior.Pick is { } pick)
        {
            int chosen = changed is IntegerValue whole ? (int)whole.Value : -1;
            dispatcher.Raise(window, node, "Change", fields.Single("Value", NullValue.Instance), async uiEvent => uiEvent.Replace(fields.Single("Value", await pick(chosen) ?? NullValue.Instance)));
            return;
        }

        behavior.Values[property] = changed;
        Func<ScriptValue, ValueTask>? write = behavior.WriteBack.GetValueOrDefault(property);
        string field = property switch
        {
            "Checked" => "Checked",
            "SelectedIndex" => "Index",
            _ => "Value",
        };
        Func<UiEvent, ValueTask>? before = write is null ? null : _ => write(changed);
        if (property is "Value" or "Checked" or "SelectedIndex" or "Ratio")
        {
            dispatcher.Raise(window, node, "Change", fields.Single(field, changed), before);
        }
    }

    /// <inheritdoc />
    public void Submit(SceneNode node, string value)
        => dispatcher.Raise(window, node, "Submit", fields.Single("Value", new TextValue(value)));

    /// <inheritdoc />
    public void Scrolled(SceneNode node, double x, double y)
    {
        NodeBehavior? behavior = window.FindBehavior(node);
        if (behavior is not null)
        {
            behavior.Values["ScrollX"] = new NumberValue(x);
            behavior.Values["ScrollY"] = new NumberValue(y);
        }

        dispatcher.Raise(window, node, "Scroll", [new("X", new NumberValue(x)), new("Y", new NumberValue(y))]);
    }

    /// <inheritdoc />
    public void FocusChanged(SceneNode node, bool gained)
        => dispatcher.Raise(window, node, gained ? "GotFocus" : "LostFocus", []);

    /// <inheritdoc />
    public void WindowFocusChanged(bool gained)
        => dispatcher.Raise(window, window.Root, gained ? "GotFocus" : "LostFocus", []);

    /// <inheritdoc />
    public void Resized(int width, int height)
    {
        window.Values["Width"] = new IntegerValue(width);
        window.Values["Height"] = new IntegerValue(height);
        dispatcher.Raise(window, window.Root, "Resize", [new("Width", new IntegerValue(width)), new("Height", new IntegerValue(height))]);
    }

    /// <inheritdoc />
    public void CloseRequested(WindowCloseRequest request)
    {
        request.Defer();
        dispatcher.Start("close window", window, async token => await closer.Close(window, null, false, token));
    }

    /// <inheritdoc />
    public void FilesDropped(IReadOnlyList<string> paths, double x, double y)
        => dispatcher.Raise(window, window.Root, "Drop", fields.Single("Paths", ListValue.Of(paths.Select(path => (ScriptValue)new TextValue(path)))));

    private void OpenContextMenu(SceneNode target, UiPointerArgs args)
    {
        for (SceneNode? current = target; current is not null; current = current.Parent)
        {
            SceneNode? menu = current.Children.FirstOrDefault(child => child.Kind == SceneWidgetKind.ContextMenu);
            if (menu is null)
            {
                continue;
            }

            CloseContextMenusOutside(null);
            menu.Properties.Set("OpenX", args.WindowX);
            menu.Properties.Set("OpenY", args.WindowY);
            menu.Properties.Set("Open", true);
            return;
        }
    }

    private void CloseContextMenusOutside(SceneNode? clicked)
    {
        foreach (SceneNode menu in window.Root.Descendants().Where(candidate => candidate.Kind == SceneWidgetKind.ContextMenu && candidate.Properties.Get("Open", false)))
        {
            if (clicked is null || !menu.Contains(clicked))
            {
                menu.Properties.Set("Open", false);
            }
        }
    }

    /// <summary>
    /// Handles the built-in meaning of a click that lists, tables and menus give it: selects a row, sorts by a column header, opens and closes menus. Selection and sorting go through the scheduler.
    /// </summary>
    private void HandleStructure(SceneNode node, UiPointerArgs args)
    {
        for (SceneNode? current = node; current is not null; current = current.Parent)
        {
            if (current.Kind is SceneWidgetKind.ListItem or SceneWidgetKind.TableRow && current.Parent is { } collection && window.FindBehavior(collection) is { Select: not null } behavior && current.Enabled)
            {
                int index = current.Properties.Get("ItemIndex", current.GetRowIndex(collection.Children.ToList().IndexOf(current)));
                dispatcher.Raise(window, collection, "Select", fields.Single("Index", new IntegerValue(index)), _ => behavior.Select!(index));
                return;
            }

            double tableX = args.WindowX - current.Bounds.X;
            double tableY = args.WindowY - current.Bounds.Y;
            if (current.Kind == SceneWidgetKind.TableView && window.FindBehavior(current) is { Sort: not null } table && tableY >= 0 && tableY < geometry.TableHeaderHeight(current) && current.Properties.Get("Sortable", true))
            {
                double x = tableX + current.ScrollX;
                double edge = 0;
                for (int column = 0; column < current.ColumnWidths.Count; column++)
                {
                    edge += current.ColumnWidths[column];
                    if (x < edge)
                    {
                        int clicked = column;
                        dispatcher.Raise(window, current, "SortChange", [new("ColumnIndex", new IntegerValue(clicked)), new("Direction", NullValue.Instance)], async uiEvent =>
                        {
                            await table.Sort!(clicked);
                            uiEvent.Replace([new("ColumnIndex", new IntegerValue(clicked)), new("Direction", table.Values.GetValueOrDefault("SortDirection") is { } direction ? BuiltinEnumerations.Find("SortDirection")!.Member(direction.ToText()) : NullValue.Instance)]);
                        });
                        return;
                    }
                }
            }

            if (current.Kind == SceneWidgetKind.Menu)
            {
                bool open = current.Properties.Get("Open", false);
                foreach (SceneNode sibling in current.Parent?.Children ?? [])
                {
                    if (sibling.Kind == SceneWidgetKind.Menu)
                    {
                        sibling.Properties.Set("Open", false);
                    }
                }

                current.Properties.Set("Open", !open);
                return;
            }

            if (current.Kind == SceneWidgetKind.MenuItem)
            {
                foreach (SceneNode menu in node.Root.Descendants().Where(candidate => candidate.Kind is SceneWidgetKind.Menu or SceneWidgetKind.ContextMenu))
                {
                    menu.Properties.Set("Open", false);
                }

                return;
            }
        }
    }
}
