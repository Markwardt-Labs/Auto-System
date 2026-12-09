namespace Markwardt.ControlScript;

/// <summary>
/// The address of one accessible object: the bus name of its application and its object path.
/// </summary>
/// <param name="Bus">The unique bus name of the application.</param>
/// <param name="Path">The object path.</param>
internal sealed record AccessibleRef(string Bus, string Path);
