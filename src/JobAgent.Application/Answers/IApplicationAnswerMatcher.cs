using JobAgent.Domain.Enums;

namespace JobAgent.Application.Answers;

public sealed class AnswerMatchResult
{
    public Guid? AnswerId { get; init; }
    public string? Question { get; init; }
    public string? Answer { get; init; }
    public AnswerCategory? Category { get; init; }
    public double Confidence { get; init; }
    public bool NeedsReview { get; init; }
    public string Status { get; init; } = "NeedsReview";
}

public interface IApplicationAnswerMatcher
{
    Task<AnswerMatchResult> MatchAsync(string question, CancellationToken cancellationToken = default);
}
