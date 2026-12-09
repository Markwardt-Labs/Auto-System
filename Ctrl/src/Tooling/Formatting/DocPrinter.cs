namespace Markwardt.ControlScript;

/// <summary>
/// Lays out layout documents within a line limit.
/// </summary>
internal interface IDocPrinter
{
    /// <summary>
    /// Prints a document that starts at the given indentation. Groups that do not fit on their line are broken, and groups marked to break are always broken.
    /// </summary>
    /// <param name="doc">The document.</param>
    /// <param name="indent">The number of spaces of the line the document starts on.</param>
    /// <param name="width">The line limit.</param>
    /// <returns>The text, whose lines after the first carry their indentation but whose first line does not.</returns>
    string Print(Doc doc, int indent, int width);

    /// <summary>
    /// Prints a document on one line, ignoring forced breaks.
    /// </summary>
    /// <param name="doc">The document.</param>
    /// <returns>The text.</returns>
    string PrintFlat(Doc doc);
}

/// <inheritdoc />
internal sealed class DocPrinter : IDocPrinter
{
    private readonly Dictionary<Doc, bool> forced = new(ReferenceEqualityComparer.Instance);

    /// <inheritdoc />
    public string Print(Doc doc, int indent, int width)
    {
        StringBuilder output = new();
        int position = indent;
        List<(int Indent, bool Flat, Doc Doc)> stack = [(indent, false, doc)];
        while (stack.Count > 0)
        {
            (int level, bool flat, Doc current) = stack[^1];
            stack.RemoveAt(stack.Count - 1);
            switch (current.Kind)
            {
                case DocKind.Text:
                    output.Append(current.Text);
                    position += Width(current.Text);
                    break;
                case DocKind.Concat:
                    for (int index = current.Children.Count - 1; index >= 0; index--)
                    {
                        stack.Add((level, flat, current.Children[index]));
                    }

                    break;
                case DocKind.Indent:
                    stack.Add((level + 2, flat, current.Children[0]));
                    break;
                case DocKind.Line or DocKind.SoftLine:
                    if (flat)
                    {
                        if (current.Kind == DocKind.Line)
                        {
                            output.Append(' ');
                            position++;
                        }
                    }
                    else
                    {
                        output.Append('\n').Append(' ', level);
                        position = level;
                    }

                    break;
                case DocKind.Group:
                    Doc content = current.Children[0];
                    bool breaks = IsForced(current) || (!flat && !Fits(width - position, (level, true, content), stack));
                    stack.Add((level, !breaks, content));
                    break;
                case DocKind.Choice:
                    Doc standard = current.Children[0];
                    if (flat || (!IsForced(standard) && Fits(width - position, (level, true, standard), stack)))
                    {
                        stack.Add((level, flat, standard));
                    }
                    else if (Fits(width - position, (level, false, current.Children[1]), stack))
                    {
                        stack.Add((level, false, current.Children[1]));
                    }
                    else
                    {
                        stack.Add((level, false, standard));
                    }

                    break;
            }
        }

        return output.ToString();
    }

    /// <inheritdoc />
    public string PrintFlat(Doc doc)
    {
        StringBuilder output = new();
        Flatten(doc, output);
        return output.ToString();
    }

    private void Flatten(Doc doc, StringBuilder output)
    {
        switch (doc.Kind)
        {
            case DocKind.Text:
                output.Append(doc.Text);
                break;
            case DocKind.Line:
                output.Append(' ');
                break;
            case DocKind.SoftLine:
                break;
            case DocKind.Choice:
                Flatten(doc.Children[0], output);
                break;
            default:
                foreach (Doc child in doc.Children)
                {
                    Flatten(child, output);
                }

                break;
        }
    }

    private bool IsForced(Doc doc)
    {
        if (doc.Kind == DocKind.Choice)
        {
            return false;
        }

        if (doc.Kind == DocKind.Group && doc.ForceBreak)
        {
            return true;
        }

        if (forced.TryGetValue(doc, out bool known))
        {
            return known;
        }

        bool result = doc.Children.Any(IsForced);
        forced[doc] = result;
        return result;
    }

    private bool Fits(int remaining, (int Indent, bool Flat, Doc Doc) candidate, List<(int Indent, bool Flat, Doc Doc)> rest)
    {
        List<(int Indent, bool Flat, Doc Doc)> pending = [candidate];
        int restIndex = rest.Count;
        while (remaining >= 0)
        {
            if (pending.Count == 0)
            {
                if (restIndex == 0)
                {
                    return true;
                }

                pending.Add(rest[--restIndex]);
                continue;
            }

            (int level, bool flat, Doc current) = pending[^1];
            pending.RemoveAt(pending.Count - 1);
            switch (current.Kind)
            {
                case DocKind.Text:
                    remaining -= Width(current.Text);
                    break;
                case DocKind.Concat or DocKind.Indent:
                    for (int index = current.Children.Count - 1; index >= 0; index--)
                    {
                        pending.Add((level, flat, current.Children[index]));
                    }

                    break;
                case DocKind.Line:
                    if (!flat)
                    {
                        return true;
                    }

                    remaining--;
                    break;
                case DocKind.SoftLine:
                    if (!flat)
                    {
                        return true;
                    }

                    break;
                case DocKind.Group:
                    bool groupFlat = flat && !IsForced(current);
                    pending.Add((level, groupFlat, current.Children[0]));
                    break;
                case DocKind.Choice:
                    pending.Add((level, flat, current.Children[0]));
                    break;
            }
        }

        return false;
    }

    private int Width(string text)
    {
        int count = 0;
        foreach (char character in text)
        {
            if (!char.IsLowSurrogate(character))
            {
                count++;
            }
        }

        return count;
    }
}
