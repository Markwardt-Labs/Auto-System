namespace Markwardt.AutoSystem;

/// <summary>Puts a question of an agent to the user.</summary>
public interface IQuestionAsker
{
    /// <summary>Asks a question and waits for the user's answer, however long that takes.</summary>
    /// <param name="question">The question.</param>
    /// <param name="session">The session that asks, or null when the question belongs to none that can be reopened.</param>
    /// <param name="cancellation">Withdraws the question.</param>
    Task<string> Ask(string question, string? session = null, CancellationToken cancellation = default);
}
