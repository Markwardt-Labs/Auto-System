namespace Markwardt.AutoSystem;

/// <summary>One thing the install page sets up.</summary>
/// <param name="Name">What it is.</param>
/// <param name="State">How far it got.</param>
/// <param name="Detail">A short line about it, or empty.</param>
public sealed record PreparationItem(string Name, PreparationState State, string Detail);
