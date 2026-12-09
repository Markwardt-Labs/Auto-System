#pragma warning disable CA1416 // Unix file modes exist on Linux, the only platform the host layer runs on

namespace Markwardt.ControlScript;

/// <summary>
/// Opens SQLite databases for scripts.
/// </summary>
internal interface IDatabaseFactory
{
    /// <summary>
    /// Opens or creates a database file, creating missing parent folders; a created file is readable only by the user.
    /// </summary>
    /// <param name="path">The absolute path.</param>
    /// <returns>The connection.</returns>
    /// <exception cref="ScriptException">An <c>InputOutputError</c> when the folder or file cannot be created and a <c>DatabaseError</c> when the file is not a database.</exception>
    IDatabaseConnection Open(string path);

    /// <summary>
    /// Opens a private in-memory database.
    /// </summary>
    /// <returns>The connection.</returns>
    IDatabaseConnection OpenInMemory();
}

/// <summary>
/// The default factory.
/// </summary>
internal sealed class DatabaseFactory : IDatabaseFactory
{
    /// <inheritdoc />
    public IDatabaseConnection Open(string path)
    {
        try
        {
            string? parent = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(parent))
            {
                Directory.CreateDirectory(parent);
            }

            if (!File.Exists(path))
            {
                using FileStream created = new(path, new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write, UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite });
            }

            return new DatabaseConnection(new SqliteConnectionStringBuilder { DataSource = path, Mode = SqliteOpenMode.ReadWriteCreate, Pooling = false }.ToString());
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw ScriptException.InputOutputError($"Cannot open the database '{path}': {exception.Message}", MapValue.Of([new("Path", path), new("Operation", "open")]));
        }
        catch (SqliteException exception)
        {
            throw ScriptException.DatabaseError($"Cannot open the database '{path}': {exception.Message}", MapValue.Of([new("Path", path)]));
        }
    }

    /// <inheritdoc />
    public IDatabaseConnection OpenInMemory()
        => new DatabaseConnection(new SqliteConnectionStringBuilder { DataSource = ":memory:", Mode = SqliteOpenMode.Memory, Pooling = false }.ToString());
}
