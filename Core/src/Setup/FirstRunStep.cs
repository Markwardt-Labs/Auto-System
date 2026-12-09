namespace Markwardt.AutoSystem;

/// <summary>The pages of the first-run flow.</summary>
public enum FirstRunStep
{
    /// <summary>Get the machine online.</summary>
    Network,

    /// <summary>Optionally protect the computer with a password.</summary>
    Password,

    /// <summary>Choose the provider, install it, sign in and create the first agent, which the pages of <see cref="IAgentSetup" /> do.</summary>
    Agent,

    /// <summary>The agent sets the computer up.</summary>
    Setup,

    /// <summary>Finished: the normal shell takes over.</summary>
    Done,
}
