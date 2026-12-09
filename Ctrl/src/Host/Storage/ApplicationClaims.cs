namespace Markwardt.ControlScript;

/// <summary>
/// Enforces that an application name belongs to one file: a different file claiming the same name is an error unless both declare <c>SharedStorage</c>.
/// </summary>
internal interface IApplicationClaims
{
    /// <summary>
    /// Records that a file uses an application name, or checks the record that is already there.
    /// </summary>
    /// <param name="application">The <c>application</c> name.</param>
    /// <param name="file">The absolute path of the file that declares it.</param>
    /// <param name="sharedStorage">Whether the file declares <c>SharedStorage: true</c>.</param>
    /// <param name="cancellation">Cancels the claim.</param>
    /// <returns>A task completing when the claim is accepted.</returns>
    /// <exception cref="ScriptException">A <c>UserError</c> when another file owns the name and not both share it.</exception>
    ValueTask Claim(string application, string file, bool sharedStorage, CancellationToken cancellation = default);
}

/// <summary>
/// The default claims, recorded at <c>app/&lt;name&gt;/owner</c> in the data store.
/// </summary>
/// <param name="access">The store access.</param>
/// <param name="keys">The key rules.</param>
internal sealed class ApplicationClaims(IStoreAccess access, IStoreKeys keys) : IApplicationClaims
{
    /// <inheritdoc />
    public async ValueTask Claim(string application, string file, bool sharedStorage, CancellationToken cancellation = default)
    {
        if (!keys.IsSegment(application))
        {
            throw ScriptException.ValueError($"The application name '{application}' must be letters, digits, '.', '_' or '-' to have storage");
        }

        string key = $"app/{application}/owner";
        ScriptValue claim = MapValue.Of([new("File", new StringValue(file)), new("SharedStorage", BooleanValue.Of(sharedStorage))]);
        await access.Update(key, current =>
        {
            if (current is MapValue owner && owner.Get("File") is StringValue ownerFile && ownerFile.Text != file)
            {
                bool bothShare = sharedStorage && owner.Get("SharedStorage") is BooleanValue { Value: true };
                if (!bothShare)
                {
                    throw ScriptException.UserError($"The application name '{application}' is already used by '{ownerFile.Text}'; both files must declare SharedStorage: true to share it");
                }

                return ValueTask.FromResult(current);
            }

            return ValueTask.FromResult(claim);
        }, NullValue.Instance, "runtime", cancellation);
    }
}
