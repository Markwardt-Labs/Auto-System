namespace Markwardt.ControlScript;

/// <summary>
/// Compares syntax trees structurally while ignoring source positions, which is how tooling proves that an edit did not change meaning.
/// </summary>
internal interface ISyntaxComparer
{
    /// <summary>
    /// Compares two trees.
    /// </summary>
    /// <param name="first">The first tree.</param>
    /// <param name="second">The second tree.</param>
    /// <returns>True when the trees have the same shape and values, whatever their spans.</returns>
    bool AreEqual(SyntaxNode first, SyntaxNode second);

    /// <summary>
    /// Finds where two trees first differ.
    /// </summary>
    /// <param name="first">The first tree.</param>
    /// <param name="second">The second tree.</param>
    /// <returns>A description of the first difference with the path of properties that leads to it, or null when the trees are equal.</returns>
    string? FirstDifference(SyntaxNode first, SyntaxNode second);
}

/// <inheritdoc />
internal sealed class SyntaxComparer : ISyntaxComparer
{
    private readonly ConcurrentDictionary<Type, PropertyInfo[]> properties = new();

    /// <inheritdoc />
    public bool AreEqual(SyntaxNode first, SyntaxNode second)
        => FirstDifference(first, second) is null;

    /// <inheritdoc />
    public string? FirstDifference(SyntaxNode first, SyntaxNode second)
        => Difference(first, second, first.GetType().Name);

    private string? Difference(object? first, object? second, string path)
    {
        if (first is null || second is null)
        {
            return first is null && second is null ? null : $"{path}: {first ?? "null"} versus {second ?? "null"}";
        }

        if (first is not string && first is IEnumerable leftSequence && second is not string && second is IEnumerable rightSequence)
        {
            object?[] leftItems = [.. leftSequence.Cast<object?>()];
            object?[] rightItems = [.. rightSequence.Cast<object?>()];
            if (leftItems.Length != rightItems.Length)
            {
                return $"{path}: {leftItems.Length} items versus {rightItems.Length}";
            }

            for (int index = 0; index < leftItems.Length; index++)
            {
                if (Difference(leftItems[index], rightItems[index], $"{path}[{index}]") is { } found)
                {
                    return found;
                }
            }

            return null;
        }

        if (first.GetType() != second.GetType())
        {
            return $"{path}: {first.GetType().Name} versus {second.GetType().Name}";
        }

        if (first is SyntaxNode)
        {
            PropertyInfo[] infos = properties.GetOrAdd(first.GetType(), type => [.. type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Where(property => property.Name is not (nameof(SyntaxNode.Span) or "IsInline") && property.GetIndexParameters().Length == 0)]);
            foreach (PropertyInfo info in infos)
            {
                if (Difference(info.GetValue(first), info.GetValue(second), $"{path}.{info.Name}") is { } found)
                {
                    return found;
                }
            }

            return null;
        }

        if (first is string)
        {
            return first.Equals(second) ? null : $"{path}: '{first}' versus '{second}'";
        }

        return first.Equals(second) ? null : $"{path}: {first} versus {second}";
    }
}
