namespace Markwardt.ControlScript;

/// <summary>
/// A bag of named property values of one node, state block or style. Style properties are converted to their canonical typed values and shorthands are expanded when set; any other name is stored as given.
/// </summary>
internal sealed class SceneProperties : IEnumerable<KeyValuePair<string, object?>>
{
    private static readonly StylePropertyCatalog catalog = new();

    /// <summary>
    /// Initializes an empty bag.
    /// </summary>
    /// <param name="changed">A callback invoked after every change.</param>
    public SceneProperties(Action? changed = null)
        => this.changed = changed;

    private readonly Dictionary<string, object?> values = [];

    private readonly Action? changed;

    /// <summary>
    /// Gets the number of stored entries.
    /// </summary>
    public int Count => values.Count;

    /// <summary>
    /// Gets the names of the stored entries.
    /// </summary>
    public IEnumerable<string> Names => values.Keys;

    /// <summary>
    /// Sets or clears a property.
    /// </summary>
    /// <param name="name">The property name as written in the language.</param>
    /// <param name="value">The raw value; null clears the property.</param>
    /// <exception cref="ArgumentException">The value does not suit a style property.</exception>
    public void Set(string name, object? value)
    {
        foreach (KeyValuePair<string, object?> entry in catalog.Normalize(name, value))
        {
            if (entry.Value is null)
            {
                values.Remove(entry.Key);
            }
            else
            {
                values[entry.Key] = entry.Value;
            }
        }

        changed?.Invoke();
    }

    /// <summary>
    /// Removes a property.
    /// </summary>
    /// <param name="name">The property name.</param>
    /// <returns>True when it was present.</returns>
    public bool Remove(string name)
    {
        bool removed = values.Remove(name);
        if (removed)
        {
            changed?.Invoke();
        }

        return removed;
    }

    /// <summary>
    /// Removes every property.
    /// </summary>
    public void Clear()
    {
        values.Clear();
        changed?.Invoke();
    }

    /// <summary>
    /// Determines whether a property is stored.
    /// </summary>
    /// <param name="name">The canonical property name.</param>
    /// <returns>True when present.</returns>
    public bool Contains(string name)
        => values.ContainsKey(name);

    /// <summary>
    /// Reads a stored value.
    /// </summary>
    /// <param name="name">The canonical property name.</param>
    /// <param name="value">The value when present.</param>
    /// <returns>True when present.</returns>
    public bool TryGet(string name, out object? value)
        => values.TryGetValue(name, out value);

    /// <summary>
    /// Reads a stored value as a type, converting numbers between numeric types.
    /// </summary>
    /// <typeparam name="T">The wanted type.</typeparam>
    /// <param name="name">The property name.</param>
    /// <param name="fallback">The value when missing or not convertible.</param>
    /// <returns>The value or the fallback.</returns>
    public T Get<T>(string name, T fallback = default!)
    {
        if (!values.TryGetValue(name, out object? value) || value is null)
        {
            return fallback;
        }

        if (value is T typed)
        {
            return typed;
        }

        try
        {
            return typeof(T).IsEnum ? (T)Enum.Parse(typeof(T), value.ToString()!, true) : (T)Convert.ChangeType(value, Nullable.GetUnderlyingType(typeof(T)) ?? typeof(T), System.Globalization.CultureInfo.InvariantCulture);
        }
        catch (Exception exception) when (exception is InvalidCastException or FormatException or OverflowException or ArgumentException)
        {
            return fallback;
        }
    }

    /// <summary>
    /// Copies every entry into another bag, replacing equal names.
    /// </summary>
    /// <param name="target">The receiving bag.</param>
    public void CopyTo(SceneProperties target)
    {
        target.values.Clear();
        foreach (KeyValuePair<string, object?> entry in values)
        {
            target.values[entry.Key] = entry.Value;
        }

        target.changed?.Invoke();
    }

    /// <summary>
    /// Determines whether another bag holds equal entries.
    /// </summary>
    /// <param name="other">The other bag.</param>
    /// <returns>True when both hold the same names and equal values.</returns>
    public bool SameAs(SceneProperties other)
        => values.Count == other.values.Count && values.All(entry => other.values.TryGetValue(entry.Key, out object? value) && ValueEquals(entry.Value, value));

    /// <inheritdoc />
    public IEnumerator<KeyValuePair<string, object?>> GetEnumerator()
        => values.GetEnumerator();

    /// <inheritdoc />
    IEnumerator IEnumerable.GetEnumerator()
        => GetEnumerator();

    private bool ValueEquals(object? a, object? b)
        => a is IEnumerable first and not string && b is IEnumerable second and not string
            ? first.Cast<object?>().SequenceEqual(second.Cast<object?>())
            : Equals(a, b);
}
