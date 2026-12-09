namespace Markwardt.AutoSystem;

/// <summary>Looks users up in the passwd file.</summary>
public static class UnixUsers
{
    /// <summary>Finds the numeric id of a user.</summary>
    /// <param name="name">The user name.</param>
    /// <param name="passwdPath">The passwd file.</param>
    public static int? GetUid(string name, string passwdPath = "/etc/passwd")
    {
        if (!File.Exists(passwdPath))
        {
            return null;
        }

        foreach (string line in File.ReadLines(passwdPath))
        {
            string[] fields = line.Split(':');
            if (fields.Length > 2 && fields[0] == name && int.TryParse(fields[2], CultureInfo.InvariantCulture, out int uid))
            {
                return uid;
            }
        }

        return null;
    }

    /// <summary>Gives the runtime directory a login session of the user would get, such as /run/user/1001.</summary>
    /// <param name="name">The user name.</param>
    /// <param name="passwdPath">The passwd file.</param>
    public static string? RuntimeDirectory(string name, string passwdPath = "/etc/passwd")
        => GetUid(name, passwdPath) is int uid ? $"/run/user/{uid}" : null;
}
