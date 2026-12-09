namespace Markwardt.ControlScript;

/// <summary>
/// Patches a retained tree to match a freshly built desired tree by matching nodes on their keys, keeping node objects and their interaction state (hover, focus, scroll offsets) where the identity holds.
/// </summary>
internal interface ISceneReconciler
{
    /// <summary>
    /// Updates <paramref name="current" /> in place to look like <paramref name="desired" />. Nodes are matched among siblings by key and kind; matching nodes keep their identity, new nodes are moved over from the desired tree (which is consumed), and missing ones are removed. The roots must share key and kind.
    /// </summary>
    /// <param name="current">The live tree.</param>
    /// <param name="desired">The tree to match; its nodes are moved into the live tree and it is left unusable.</param>
    /// <returns>What changed.</returns>
    /// <exception cref="ArgumentException">The roots differ in key or kind.</exception>
    ScenePatchResult Reconcile(SceneNode current, SceneNode desired);
}

/// <inheritdoc />
internal sealed class SceneReconciler : ISceneReconciler
{
    /// <inheritdoc />
    public ScenePatchResult Reconcile(SceneNode current, SceneNode desired)
    {
        if (current.Key != desired.Key || current.Kind != desired.Kind)
        {
            throw new ArgumentException("The roots must have the same key and kind.", nameof(desired));
        }

        int added = 0;
        int removed = 0;
        int updated = 0;
        int moved = 0;
        Merge(current, desired, ref added, ref removed, ref updated, ref moved);
        return new ScenePatchResult(added, removed, updated, moved);
    }

    private void Merge(SceneNode current, SceneNode desired, ref int added, ref int removed, ref int updated, ref int moved)
    {
        if (CopyContent(current, desired))
        {
            updated++;
        }

        SceneNode[] wanted = [.. desired.Children];
        HashSet<SceneNode> keep = [];
        List<SceneNode> ordered = [];
        foreach (SceneNode want in wanted)
        {
            SceneNode? existing = current.Child(want.Key);
            if (existing is not null && existing.Kind == want.Kind)
            {
                Merge(existing, want, ref added, ref removed, ref updated, ref moved);
                keep.Add(existing);
                ordered.Add(existing);
            }
            else
            {
                if (existing is not null)
                {
                    removed += existing.Descendants().Count();
                    current.RemoveChild(existing);
                }

                desired.RemoveChild(want);
                current.AddChild(want);
                added += want.Descendants().Count();
                keep.Add(want);
                ordered.Add(want);
            }
        }

        foreach (SceneNode stale in current.Children.Where(child => !keep.Contains(child)).ToArray())
        {
            removed += stale.Descendants().Count();
            current.RemoveChild(stale);
        }

        for (int index = 0; index < ordered.Count; index++)
        {
            if (current.Children[index] != ordered[index])
            {
                current.MoveChild(ordered[index], index);
                moved++;
            }
        }
    }

    private bool CopyContent(SceneNode current, SceneNode desired)
    {
        bool changed = false;
        if (current.Name != desired.Name)
        {
            current.Name = desired.Name;
            changed = true;
        }

        if (current.Text != desired.Text)
        {
            current.Text = desired.Text;
            changed = true;
        }

        if (current.Tooltip != desired.Tooltip)
        {
            current.Tooltip = desired.Tooltip;
            changed = true;
        }

        if (current.Visible != desired.Visible)
        {
            current.Visible = desired.Visible;
            changed = true;
        }

        changed |= Assign(current.Enabled, desired.Enabled, value => current.Enabled = value);
        changed |= Assign(current.Selected, desired.Selected, value => current.Selected = value);
        if (current.Focusable != desired.Focusable || current.TabIndex != desired.TabIndex)
        {
            current.Focusable = desired.Focusable;
            current.TabIndex = desired.TabIndex;
            changed = true;
        }

        if (!current.Properties.SameAs(desired.Properties))
        {
            desired.Properties.CopyTo(current.Properties);
            changed = true;
        }

        if (!current.Styles.SequenceEqual(desired.Styles))
        {
            current.Styles.Clear();
            foreach (SceneStyle style in desired.Styles)
            {
                current.Styles.Add(style);
            }

            current.Invalidate();
            changed = true;
        }

        changed |= CopyStates(current, desired);
        changed |= CopyParts(current, desired);
        if (!current.Components.SequenceEqual(desired.Components) || current.WindowDrag != desired.WindowDrag)
        {
            current.Components = desired.Components;
            current.WindowDrag = desired.WindowDrag;
            current.Invalidate();
            changed = true;
        }

        if (!current.LocalStyles.SequenceEqual(desired.LocalStyles))
        {
            current.LocalStyles.Clear();
            foreach (SceneStyle style in desired.LocalStyles)
            {
                current.LocalStyles.Add(style);
            }

            current.Invalidate();
            changed = true;
        }

        if (!current.CanvasCommands.SequenceEqual(desired.CanvasCommands))
        {
            current.SetCanvasCommands(desired.CanvasCommands);
            changed = true;
        }

        return changed;
    }

    private bool Assign(bool existing, bool wanted, Action<bool> setter)
    {
        if (existing == wanted)
        {
            return false;
        }

        setter(wanted);
        return true;
    }

    private bool CopyStates(SceneNode current, SceneNode desired)
    {
        bool changed = false;
        foreach (SceneState state in Enum.GetValues<SceneState>())
        {
            bool has = current.StateStyles.TryGetValue(state, out SceneProperties? existing);
            bool wants = desired.StateStyles.TryGetValue(state, out SceneProperties? wanted);
            if (wants && (!has || !existing!.SameAs(wanted!)))
            {
                wanted!.CopyTo(current.StateStyle(state));
                changed = true;
            }
            else if (has && !wants)
            {
                current.RemoveStateStyle(state);
                changed = true;
            }
        }

        return changed;
    }

    private bool CopyParts(SceneNode current, SceneNode desired)
    {
        bool changed = false;
        foreach (KeyValuePair<string, ScenePartBlock> wanted in desired.PartStyles)
        {
            if (!current.PartStyles.TryGetValue(wanted.Key, out ScenePartBlock? existing) || !existing.SameAs(wanted.Value))
            {
                wanted.Value.CopyTo(current.PartStyle(wanted.Key));
                changed = true;
            }
        }

        foreach (string stale in current.PartStyles.Keys.Where(name => !desired.PartStyles.ContainsKey(name)).ToArray())
        {
            current.RemovePartStyle(stale);
            changed = true;
        }

        return changed;
    }
}
