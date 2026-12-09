namespace Markwardt.ControlScript;

/// <summary>
/// Holds the fonts that themes load from files, so that their family names can be used in <c>Font</c>.
/// </summary>
internal interface IFontCatalog
{
    /// <summary>
    /// Gets a number that changes whenever a font is registered, so that caches keyed by font lookups can be invalidated.
    /// </summary>
    int Version { get; }

    /// <summary>
    /// Gets the registered family names.
    /// </summary>
    IReadOnlyCollection<string> Families { get; }

    /// <summary>
    /// Loads a font file and registers its family name. Loading the same file again changes nothing.
    /// </summary>
    /// <param name="path">The path of a font file; a leading <c>~</c> stands for the home directory.</param>
    /// <returns>The family name, or null when the file is missing or is not a font.</returns>
    string? Load(string path);

    /// <summary>
    /// Finds the registered face of a family that fits a weight and slant best.
    /// </summary>
    /// <param name="family">The family name, ignoring case.</param>
    /// <param name="weight">The wanted weight from 100 to 900.</param>
    /// <param name="italic">Whether an italic face is wanted.</param>
    /// <returns>The typeface, or null when the family is not registered.</returns>
    SKTypeface? Find(string family, int weight, bool italic);
}

/// <inheritdoc />
internal sealed class FontCatalog : IFontCatalog
{
    private readonly Lock gate = new();

    private readonly Dictionary<string, SKTypeface> loaded = new(StringComparer.Ordinal);

    private readonly Dictionary<string, List<SKTypeface>> families = new(StringComparer.OrdinalIgnoreCase);

    /// <inheritdoc />
    public int Version { get; private set; }

    /// <inheritdoc />
    public IReadOnlyCollection<string> Families
    {
        get
        {
            lock (gate)
            {
                return [.. families.Keys];
            }
        }
    }

    /// <inheritdoc />
    public string? Load(string path)
    {
        string full = Expand(path);
        lock (gate)
        {
            if (loaded.TryGetValue(full, out SKTypeface? existing))
            {
                return existing.FamilyName;
            }

            if (!File.Exists(full))
            {
                return null;
            }

            SKTypeface? typeface = SKTypeface.FromFile(full);
            if (typeface is null)
            {
                return null;
            }

            loaded[full] = typeface;
            if (!families.TryGetValue(typeface.FamilyName, out List<SKTypeface>? faces))
            {
                faces = [];
                families[typeface.FamilyName] = faces;
            }

            faces.Add(typeface);
            Version++;
            return typeface.FamilyName;
        }
    }

    /// <inheritdoc />
    public SKTypeface? Find(string family, int weight, bool italic)
    {
        lock (gate)
        {
            if (!families.TryGetValue(family, out List<SKTypeface>? faces))
            {
                return null;
            }

            return faces
                .OrderBy(face => Math.Abs(face.FontWeight - weight) + (face.IsItalic == italic ? 0 : 1000))
                .First();
        }
    }

    private string Expand(string path)
        => path == "~" || path.StartsWith("~/", StringComparison.Ordinal)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), path.TrimStart('~').TrimStart('/'))
            : path;
}
