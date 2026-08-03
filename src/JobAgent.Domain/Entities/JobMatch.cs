using JobAgent.Domain.Enums;

namespace JobAgent.Domain.Entities;

public class JobMatch
{
    public Guid Id { get; set; }
    public Guid JobId { get; set; }
    public Guid CandidateProfileId { get; set; }

    /// <summary>Final score used for decisions (hybrid when AI available, otherwise deterministic).</summary>
    public int Score { get; set; }
    public int DeterministicScore { get; set; }
    public int? AiFitScore { get; set; }
    public double? AiConfidence { get; set; }
    public MatchDecision Decision { get; set; }
    public string Explanation { get; set; } = string.Empty;
    public List<string> MatchingSkills { get; set; } = [];
    public List<string> MissingSkills { get; set; } = [];
    public bool IsBlocked { get; set; }
    public string? BlockReason { get; set; }
    public bool IsManualOverride { get; set; }
    public JobCandidateRelevance Relevance { get; set; } = JobCandidateRelevance.Pending;
    public string? RelevanceReason { get; set; }
    public Guid? LatestAiAnalysisId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    public Job Job { get; set; } = null!;
    public CandidateProfile CandidateProfile { get; set; } = null!;
}
