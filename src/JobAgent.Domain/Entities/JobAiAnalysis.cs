using JobAgent.Domain.Enums;

namespace JobAgent.Domain.Entities;

public class JobAiAnalysis
{
    public Guid Id { get; set; }
    public Guid JobId { get; set; }
    public Guid CandidateProfileId { get; set; }
    public string Provider { get; set; } = string.Empty;
    public string Model { get; set; } = string.Empty;
    public int FitScore { get; set; }
    public MatchDecision Recommendation { get; set; }
    public string Summary { get; set; } = string.Empty;
    public List<string> StrongMatches { get; set; } = [];
    public List<string> MissingSkills { get; set; } = [];
    public List<string> Blockers { get; set; } = [];
    public List<string> Risks { get; set; } = [];
    public string SeniorityFit { get; set; } = "Unknown";
    public string LocationFit { get; set; } = "Unknown";
    public string SalaryFit { get; set; } = "Unknown";
    public double Confidence { get; set; }
    public int? PromptTokens { get; set; }
    public int? CompletionTokens { get; set; }
    public int? TotalTokens { get; set; }
    public decimal? EstimatedCost { get; set; }
    public long DurationMs { get; set; }
    public AiAnalysisStatus Status { get; set; }
    public string? ErrorMessage { get; set; }
    public string? RawResponse { get; set; }
    public DateTime CreatedAt { get; set; }

    public Job Job { get; set; } = null!;
    public CandidateProfile CandidateProfile { get; set; } = null!;
}
