namespace Markwardt.AutoSystem;

/// <summary>The stored questions that wait for an answer.</summary>
public sealed class QuestionData
{
    /// <summary>Gets or sets the identifier the newest question got.</summary>
    public int Next { get; set; }

    /// <summary>Gets or sets the questions, oldest first.</summary>
    public List<PendingQuestion> Questions { get; set; } = [];
}
