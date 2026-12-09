namespace Markwardt.AutoSystem;

/// <summary>One subscription sign-in: the agent's login, the browser window showing the vendor's page, and the code that travels from the page back to the login.</summary>
public interface ISignInSession : IAsyncDisposable
{
    /// <summary>Raised when the address, the status or the output changed.</summary>
    event Action? Changed;

    /// <summary>Gets the address the user opens to sign in, once the agent's tool printed it.</summary>
    string? Url { get; }

    /// <summary>Gets what the agent's tool printed so far.</summary>
    string Output { get; }

    /// <summary>Gets a line about how far the sign-in is, or empty.</summary>
    string Status { get; }

    /// <summary>Gets a value indicating whether the code is taken from the browser by itself.</summary>
    bool IsAutomatic { get; }

    /// <summary>Completes with true when the agent's tool finished having signed in, and false when it did not. The browser is closed and the control screen shown by then.</summary>
    Task<bool> Completion { get; }

    /// <summary>Opens the sign-in page in the browser window (again).</summary>
    /// <param name="cancellation">Cancels the call.</param>
    Task OpenBrowser(CancellationToken cancellation = default);

    /// <summary>Gives the tool a code the user typed or pasted.</summary>
    /// <param name="code">The code.</param>
    void SubmitCode(string code);
}
