using JobAgent.Domain.Enums;

namespace JobAgent.Domain.Entities;

public class AiUsageRecord
{
    public Guid Id { get; set; }
    public Guid? JobId { get; set; }
    public Guid? CandidateProfileId { get; set; }
    public Guid? JobAiAnalysisId { get; set; }
    public string Provider { get; set; } = string.Empty;
    public string Model { get; set; } = string.Empty;
    public DateTime RequestedAt { get; set; }
    public int? PromptTokens { get; set; }
    public int? CompletionTokens { get; set; }
    public int? TotalTokens { get; set; }
    public long DurationMs { get; set; }
    public bool Success { get; set; }
    public decimal? EstimatedCost { get; set; }
    public string? ErrorMessage { get; set; }
    public AiOperationType OperationType { get; set; } = AiOperationType.JobAnalysis;
}
