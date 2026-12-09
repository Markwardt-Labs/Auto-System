namespace Markwardt.AutoSystem;

/// <summary>A sign-in in progress.</summary>
public interface IAgentLogin : IAsyncDisposable
{
    /// <summary>Raised when <see cref="Url" /> or <see cref="Output" /> changed.</summary>
    event Action? Updated;

    /// <summary>Gets the address the user opens to sign in, once the tool printed it.</summary>
    string? Url { get; }

    /// <summary>Gets what the tool printed so far, without terminal control sequences.</summary>
    string Output { get; }

    /// <summary>Completes with true when the tool exits having signed in.</summary>
    Task<bool> Completion { get; }

    /// <summary>Gives the tool the code the sign-in page showed.</summary>
    /// <param name="code">The code.</param>
    void SubmitCode(string code);
}
