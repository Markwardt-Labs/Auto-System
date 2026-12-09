namespace Markwardt.ControlScript;

/// <summary>
/// The <c>Database</c> handle.
/// </summary>
/// <param name="connection">The open connection.</param>
/// <param name="resources">The scope of the instance that opened it, which closes it when the instance stops.</param>
internal sealed class DatabaseValue(IDatabaseConnection connection, IResourceScope resources) : HandleValue, IAsyncDisposable
{
    /// <summary>
    /// Gets the connection.
    /// </summary>
    public IDatabaseConnection Connection { get; } = connection;

    /// <inheritdoc />
    public override string TypeName => "Database";

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        resources.Release(this);
        await Connection.DisposeAsync();
    }
}
