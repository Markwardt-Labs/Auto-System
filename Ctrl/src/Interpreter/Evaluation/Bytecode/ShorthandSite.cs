namespace Markwardt.ControlScript;

/// <summary>
/// An enumeration shorthand to resolve when it runs.
/// </summary>
/// <param name="Name">The member name.</param>
/// <param name="Expected">Where the expected enumeration comes from, or <see langword="null" /> when nothing is expected.</param>
internal sealed record ShorthandSite(string Name, Expectation? Expected);
