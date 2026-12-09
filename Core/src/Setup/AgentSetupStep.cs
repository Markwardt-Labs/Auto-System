namespace Markwardt.AutoSystem;

/// <summary>The pages of the flow that sets up a provider and creates an agent on it.</summary>
public enum AgentSetupStep
{
    /// <summary>Choose the provider.</summary>
    ChooseProvider,

    /// <summary>Install the provider's command line tool.</summary>
    Install,

    /// <summary>Sign in to the provider.</summary>
    SignIn,

    /// <summary>Name the agent and choose its model and the values of the model's settings.</summary>
    ChooseModel,

    /// <summary>Finished: the agent was created.</summary>
    Done,
}
