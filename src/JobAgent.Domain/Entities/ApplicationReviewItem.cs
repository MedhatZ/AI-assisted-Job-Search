using JobAgent.Domain.Enums;

namespace JobAgent.Domain.Entities;

public class ApplicationReviewItem
{
    public Guid Id { get; set; }
    public Guid ApplicationId { get; set; }
    public Guid JobId { get; set; }
    public string QuestionText { get; set; } = string.Empty;
    public string NormalizedQuestion { get; set; } = string.Empty;
    public string? FieldType { get; set; }
    public string? SuggestedAnswer { get; set; }
    public double? MatchConfidence { get; set; }
    public ApplicationReviewReason Reason { get; set; }
    public ApplicationReviewStatus Status { get; set; }
    public string? ResolvedAnswer { get; set; }
    public string? ScreenshotStorageKey { get; set; }
    public Guid? AutomationRunId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ResolvedAt { get; set; }

    public Application Application { get; set; } = null!;
    public Job Job { get; set; } = null!;
}
