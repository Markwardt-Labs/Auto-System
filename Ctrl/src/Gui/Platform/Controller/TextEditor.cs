namespace Markwardt.ControlScript;

/// <summary>
/// Caret movement, selection and editing of the <c>Input</c> and <c>TextArea</c> widgets over their scene properties (<c>Value</c>, <c>CaretIndex</c>, <c>SelectionStart</c> as the anchor and <c>SelectionEnd</c> as the caret). Lines of a text area are the logical lines between line breaks; wrapped lines are not navigated separately. Undo is not provided.
/// </summary>
internal interface ITextEditor
{
    /// <summary>
    /// Determines whether a node is an input or text area.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <returns>True for text widgets.</returns>
    bool IsTextWidget(SceneNode node);

    /// <summary>
    /// Applies a key press to a text widget: movement, selection with shift, deletion, select all, copy, cut and paste.
    /// </summary>
    /// <param name="node">The text widget.</param>
    /// <param name="key">The key.</param>
    /// <param name="modifiers">The held modifiers.</param>
    /// <param name="clipboard">The clipboard for copy, cut and paste.</param>
    /// <returns>Whether the key was used and whether the text changed.</returns>
    TextEditOutcome KeyDown(SceneNode node, Key key, ModifierKey modifiers, IPlatformClipboard clipboard);

    /// <summary>
    /// Inserts typed text at the caret, replacing the selection, subject to <c>ReadOnly</c>, <c>MaximumLength</c> and the numeric input kinds.
    /// </summary>
    /// <param name="node">The text widget.</param>
    /// <param name="text">The text.</param>
    /// <returns>Whether the text was used and whether the value changed.</returns>
    TextEditOutcome Insert(SceneNode node, string text);

    /// <summary>
    /// Places the caret at a window position, optionally extending the selection, selecting a word on a double click and everything on a triple click.
    /// </summary>
    /// <param name="node">The laid-out text widget.</param>
    /// <param name="x">The horizontal window coordinate.</param>
    /// <param name="y">The vertical window coordinate.</param>
    /// <param name="extend">True to keep the current anchor, as when dragging.</param>
    /// <param name="clickCount">The click count.</param>
    void PlaceCaret(SceneNode node, double x, double y, bool extend, int clickCount);

    /// <summary>
    /// Stores the input method composition text in the <c>Composition</c> property.
    /// </summary>
    /// <param name="node">The text widget.</param>
    /// <param name="text">The composition, empty to clear it.</param>
    void SetComposition(SceneNode node, string text);

    /// <summary>
    /// Gets the caret rectangle in window coordinates.
    /// </summary>
    /// <param name="node">The laid-out text widget.</param>
    /// <returns>The rectangle.</returns>
    SceneRect GetCaretRect(SceneNode node);
}

/// <inheritdoc />
internal sealed class TextEditor(ITextMeasurer measurer) : ITextEditor
{
    /// <inheritdoc />
    public bool IsTextWidget(SceneNode node)
        => node.Kind is SceneWidgetKind.Input or SceneWidgetKind.TextArea;

    /// <inheritdoc />
    public TextEditOutcome KeyDown(SceneNode node, Key key, ModifierKey modifiers, IPlatformClipboard clipboard)
    {
        string text = GetText(node);
        (int caret, int anchor) = GetState(node, text);
        bool shift = modifiers.HasFlag(ModifierKey.Shift);
        bool control = modifiers.HasFlag(ModifierKey.Control);
        bool multiline = node.Kind == SceneWidgetKind.TextArea;
        bool editable = !node.Properties.Get("ReadOnly", false);
        if (modifiers.HasFlag(ModifierKey.Alternate) || modifiers.HasFlag(ModifierKey.Super))
        {
            return new TextEditOutcome(false, false);
        }

        switch (key)
        {
            case Key.Left:
                Move(node, text, control ? PreviousWord(text, caret) : caret - 1, anchor, caret, shift, -1);
                return new TextEditOutcome(true, false);
            case Key.Right:
                Move(node, text, control ? NextWord(text, caret) : caret + 1, anchor, caret, shift, 1);
                return new TextEditOutcome(true, false);
            case Key.Home:
                Move(node, text, control || !multiline ? 0 : LineStart(text, caret), anchor, caret, shift, 0);
                return new TextEditOutcome(true, false);
            case Key.End:
                Move(node, text, control || !multiline ? text.Length : LineEnd(text, caret), anchor, caret, shift, 0);
                return new TextEditOutcome(true, false);
            case Key.Up or Key.Down when multiline:
                Move(node, text, VerticalTarget(text, caret, key == Key.Up ? -1 : 1), anchor, caret, shift, 0);
                return new TextEditOutcome(true, false);
            case Key.A when control:
                SetState(node, text, text.Length, 0);
                return new TextEditOutcome(true, false);
            case Key.C when control:
                Copy(node, text, caret, anchor, clipboard);
                return new TextEditOutcome(true, false);
            case Key.X when control:
                Copy(node, text, caret, anchor, clipboard);
                return new TextEditOutcome(true, editable && Replace(node, text, caret, anchor, string.Empty));
            case Key.V when control:
                return new TextEditOutcome(true, editable && PasteFrom(node, clipboard));
            case Key.Backspace when editable:
                return new TextEditOutcome(true, Delete(node, text, caret, anchor, control ? PreviousWord(text, caret) : caret - 1));
            case Key.Delete when editable:
                return new TextEditOutcome(true, Delete(node, text, caret, anchor, control ? NextWord(text, caret) : caret + 1));
            case Key.Enter when multiline && editable:
                return new TextEditOutcome(true, Replace(node, text, caret, anchor, "\n"));
            case Key.Backspace or Key.Delete:
                return new TextEditOutcome(true, false);
            default:
                return new TextEditOutcome(false, false);
        }
    }

    /// <inheritdoc />
    public TextEditOutcome Insert(SceneNode node, string text)
    {
        if (node.Properties.Get("ReadOnly", false))
        {
            return new TextEditOutcome(true, false);
        }

        string current = GetText(node);
        (int caret, int anchor) = GetState(node, current);
        return new TextEditOutcome(true, Replace(node, current, caret, anchor, text));
    }

    /// <inheritdoc />
    public void PlaceCaret(SceneNode node, double x, double y, bool extend, int clickCount)
    {
        string text = GetText(node);
        (int caret, int anchor) = GetState(node, text);
        int index = IndexAt(node, text, caret, x, y);
        if (clickCount >= 3)
        {
            SetState(node, text, text.Length, 0);
        }
        else if (clickCount == 2)
        {
            int start = PreviousWordStart(text, index);
            int end = NextWordEnd(text, index);
            SetState(node, text, end, start);
        }
        else
        {
            SetState(node, text, index, extend ? anchor : index);
        }
    }

    /// <inheritdoc />
    public void SetComposition(SceneNode node, string text)
    {
        if (text.Length == 0)
        {
            node.Properties.Remove("Composition");
        }
        else
        {
            node.Properties.Set("Composition", text);
        }
    }

    /// <inheritdoc />
    public SceneRect GetCaretRect(SceneNode node)
    {
        string text = Display(node, GetText(node));
        (int caret, _) = GetState(node, text);
        SceneRect content = node.Bounds.Deflate(node.Computed.ContentInsets);
        SceneTextStyle style = node.Computed.TextStyle;
        double lineHeight = style.LineHeightPixels;
        if (node.Kind == SceneWidgetKind.TextArea)
        {
            int line = text[..caret].Count(character => character == '\n');
            double lineX = measurer.MeasureWidth(text[LineStart(text, caret)..caret], style);
            return new SceneRect(content.X + lineX, content.Y + (line * lineHeight), 1, lineHeight);
        }

        double caretX = measurer.MeasureWidth(text[..caret], style);
        double offset = Math.Max(0, caretX - content.Width + 1);
        return new SceneRect(content.X - offset + caretX, content.Y + ((content.Height - lineHeight) / 2), 1, lineHeight);
    }

    private string GetText(SceneNode node)
        => node.Properties.Get("Value", string.Empty);

    private string Display(SceneNode node, string text)
        => node.Properties.Get("Secret", false) ? new string('•', text.Length) : text;

    private (int Caret, int Anchor) GetState(SceneNode node, string text)
    {
        int caret = Math.Clamp(node.Properties.Get("CaretIndex", text.Length), 0, text.Length);
        int anchor = Math.Clamp(node.Properties.Get("SelectionStart", caret), 0, text.Length);
        int end = Math.Clamp(node.Properties.Get("SelectionEnd", caret), 0, text.Length);
        return end == caret ? (caret, anchor) : (caret, caret);
    }

    private void SetState(SceneNode node, string text, int caret, int anchor)
    {
        if (!node.Properties.TryGet("Value", out object? stored) || !Equals(stored, text))
        {
            node.Properties.Set("Value", text);
        }

        node.Properties.Set("CaretIndex", caret);
        node.Properties.Set("SelectionStart", anchor);
        node.Properties.Set("SelectionEnd", caret);
    }

    private void Move(SceneNode node, string text, int target, int anchor, int caret, bool extend, int direction)
    {
        if (!extend && anchor != caret && direction != 0)
        {
            int edge = direction < 0 ? Math.Min(anchor, caret) : Math.Max(anchor, caret);
            SetState(node, text, edge, edge);
            return;
        }

        int next = Math.Clamp(target, 0, text.Length);
        SetState(node, text, next, extend ? anchor : next);
    }

    private bool Delete(SceneNode node, string text, int caret, int anchor, int target)
    {
        if (caret != anchor)
        {
            return Replace(node, text, caret, anchor, string.Empty);
        }

        int other = Math.Clamp(target, 0, text.Length);
        return other != caret && Replace(node, text, caret, other, string.Empty);
    }

    private bool Replace(SceneNode node, string text, int caret, int anchor, string insertion)
    {
        int low = Math.Min(caret, anchor);
        int high = Math.Max(caret, anchor);
        string accepted = Filter(node, text, low, high, insertion);
        if (accepted.Length == 0 && low == high)
        {
            return false;
        }

        string result = text[..low] + accepted + text[high..];
        int position = low + accepted.Length;
        SetState(node, result, position, position);
        return result != text;
    }

    private string Filter(SceneNode node, string text, int low, int high, string insertion)
    {
        if (insertion.Length == 0)
        {
            return insertion;
        }

        string cleaned = node.Kind == SceneWidgetKind.Input ? insertion.Replace("\r\n", " ").Replace('\n', ' ').Replace('\r', ' ') : insertion.Replace("\r\n", "\n").Replace('\r', '\n');
        SceneInputKind kind = node.Properties.Get("Kind", SceneInputKind.Text);
        if (kind != SceneInputKind.Text)
        {
            string remaining = text[..low] + text[high..];
            StringBuilder builder = new();
            foreach (char character in cleaned)
            {
                string candidatePrefix = remaining[..Math.Min(low, remaining.Length)] + builder;
                bool signAllowed = candidatePrefix.Length == 0 && !remaining.StartsWith('-') && !remaining.StartsWith('+');
                bool separator = kind == SceneInputKind.Decimal && character is '.' or ',' && !remaining.Contains('.') && !remaining.Contains(',') && !builder.ToString().Contains('.') && !builder.ToString().Contains(',');
                if (char.IsAsciiDigit(character) || (character is '-' or '+' && signAllowed) || separator)
                {
                    builder.Append(character);
                }
            }

            cleaned = builder.ToString();
        }

        int maximum = node.Properties.Get("MaximumLength", int.MaxValue);
        int room = Math.Max(0, maximum - (text.Length - (high - low)));
        return cleaned.Length > room ? cleaned[..room] : cleaned;
    }

    private void Copy(SceneNode node, string text, int caret, int anchor, IPlatformClipboard clipboard)
    {
        if (caret != anchor && !node.Properties.Get("Secret", false))
        {
            clipboard.Write(text[Math.Min(caret, anchor)..Math.Max(caret, anchor)]);
        }
    }

    private bool PasteFrom(SceneNode node, IPlatformClipboard clipboard)
    {
        string pasted = clipboard.Read();
        if (pasted.Length == 0)
        {
            return false;
        }

        string text = GetText(node);
        (int caret, int anchor) = GetState(node, text);
        return Replace(node, text, caret, anchor, pasted);
    }

    private int IndexAt(SceneNode node, string rawText, int caret, double x, double y)
    {
        string text = Display(node, rawText);
        SceneRect content = node.Bounds.Deflate(node.Computed.ContentInsets);
        SceneTextStyle style = node.Computed.TextStyle;
        if (node.Kind == SceneWidgetKind.TextArea)
        {
            string[] lines = text.Split('\n');
            int line = Math.Clamp((int)Math.Floor((y - content.Y) / style.LineHeightPixels), 0, lines.Length - 1);
            int start = lines.Take(line).Sum(entry => entry.Length + 1);
            return start + Nearest(lines[line], x - content.X, style);
        }

        double caretX = measurer.MeasureWidth(text[..Math.Min(caret, text.Length)], style);
        double offset = Math.Max(0, caretX - content.Width + 1);
        return Nearest(text, x - (content.X - offset), style);
    }

    private int Nearest(string line, double x, SceneTextStyle style)
    {
        if (x <= 0 || line.Length == 0)
        {
            return 0;
        }

        double previous = 0;
        for (int index = 1; index <= line.Length; index++)
        {
            double width = measurer.MeasureWidth(line[..index], style);
            if (width >= x)
            {
                return x - previous <= width - x ? index - 1 : index;
            }

            previous = width;
        }

        return line.Length;
    }

    private int LineStart(string text, int caret)
        => caret == 0 ? 0 : text.LastIndexOf('\n', caret - 1) + 1;

    private int LineEnd(string text, int caret)
    {
        int index = text.IndexOf('\n', caret);
        return index < 0 ? text.Length : index;
    }

    private int VerticalTarget(string text, int caret, int direction)
    {
        int start = LineStart(text, caret);
        int column = caret - start;
        if (direction < 0)
        {
            if (start == 0)
            {
                return 0;
            }

            int previousStart = LineStart(text, start - 1);
            return previousStart + Math.Min(column, start - 1 - previousStart);
        }

        int end = LineEnd(text, caret);
        if (end >= text.Length)
        {
            return text.Length;
        }

        int nextStart = end + 1;
        return nextStart + Math.Min(column, LineEnd(text, nextStart) - nextStart);
    }

    private bool IsWord(char character)
        => char.IsLetterOrDigit(character) || character == '_';

    private int NextWord(string text, int index)
    {
        int position = index;
        while (position < text.Length && !IsWord(text[position]))
        {
            position++;
        }

        while (position < text.Length && IsWord(text[position]))
        {
            position++;
        }

        return position;
    }

    private int PreviousWord(string text, int index)
    {
        int position = index;
        while (position > 0 && !IsWord(text[position - 1]))
        {
            position--;
        }

        while (position > 0 && IsWord(text[position - 1]))
        {
            position--;
        }

        return position;
    }

    private int PreviousWordStart(string text, int index)
    {
        int position = index;
        while (position > 0 && IsWord(text[position - 1]))
        {
            position--;
        }

        return position;
    }

    private int NextWordEnd(string text, int index)
    {
        int position = index;
        while (position < text.Length && IsWord(text[position]))
        {
            position++;
        }

        return position;
    }
}
