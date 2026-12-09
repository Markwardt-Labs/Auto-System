namespace Markwardt.AutoSystem;

/// <summary>The optional password that unlocks the computer after it was locked and at start.</summary>
public interface ILockPassword
{
    /// <summary>Gets a value indicating whether a password is set.</summary>
    bool IsSet { get; }

    /// <summary>Sets the password.</summary>
    /// <param name="password">The new password.</param>
    /// <param name="cancellation">Cancels the call.</param>
    Task Set(string password, CancellationToken cancellation = default);

    /// <summary>Removes the password, so that any key unlocks.</summary>
    void Clear();

    /// <summary>Tells whether a text is the password; true when none is set.</summary>
    /// <param name="attempt">The text to test.</param>
    bool Check(string attempt);
}

/// <inheritdoc />
public sealed class LockPassword(string file, int iterations = 100_000) : ILockPassword
{
    /// <inheritdoc />
    public bool IsSet => File.Exists(file) && new FileInfo(file).Length > 0;

    /// <inheritdoc />
    public async Task Set(string password, CancellationToken cancellation = default)
    {
        byte[] salt = RandomNumberGenerator.GetBytes(16);
        byte[] hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, 32);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        string temporary = file + ".tmp";
        await File.WriteAllTextAsync(temporary, $"pbkdf2-sha256${iterations}${Convert.ToHexStringLower(salt)}${Convert.ToHexStringLower(hash)}\n", cancellation);
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(temporary, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        }

        File.Move(temporary, file, overwrite: true);
    }

    /// <inheritdoc />
    public void Clear()
    {
        if (File.Exists(file))
        {
            File.Delete(file);
        }
    }

    /// <inheritdoc />
    public bool Check(string attempt)
    {
        if (!IsSet)
        {
            return true;
        }

        string[] parts = File.ReadAllText(file).Trim().Split('$');
        if (parts.Length != 4 || parts[0] != "pbkdf2-sha256" || !int.TryParse(parts[1], CultureInfo.InvariantCulture, out int count))
        {
            return false;
        }

        byte[] actual = Rfc2898DeriveBytes.Pbkdf2(attempt, Convert.FromHexString(parts[2]), count, HashAlgorithmName.SHA256, 32);
        return CryptographicOperations.FixedTimeEquals(actual, Convert.FromHexString(parts[3]));
    }
}
