namespace Markwardt.AutoSystem;

/// <summary>Output of the standing_requests tool.</summary>
/// <param name="Message">What happened, or what is wrong with the input.</param>
/// <param name="Requests">The standing requests there are.</param>
public sealed record StandingOutput(string Message, StandingRequest[] Requests);
