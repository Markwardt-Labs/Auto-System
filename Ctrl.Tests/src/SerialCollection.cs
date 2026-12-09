namespace Markwardt.ControlScript.Tests;

/// <summary>
/// A collection that xUnit runs alone, after every parallel test has finished, for tests that disturb the others (a deep stack makes every garbage collection of the process slow).
/// </summary>
[CollectionDefinition("Serial", DisableParallelization = true)]
public sealed class SerialCollection;
