using JobAgent.Domain.Enums;

namespace JobAgent.Application.Ai;

public sealed class CandidateProfileContext
{
    public required Guid ProfileId { get; init; }
    public required string FullName { get; init; }
    public required string CurrentTitle { get; init; }
    public required decimal YearsOfExperience { get; init; }
    public required WorkMode PreferredWorkMode { get; init; }
    public required IReadOnlyList<string> PreferredLocations { get; init; }
    public decimal? MinimumSalary { get; init; }
    public string? Currency { get; init; }
    public required IReadOnlyList<CandidateSkillContext> Skills { get; init; }
    /// <summary>Verified/extracted candidate facts (education, etc.) — never invent beyond this list.</summary>
    public IReadOnlyList<string> AdditionalFacts { get; init; } = [];
    /// <summary>Deterministic location eligibility note (country covers cities).</summary>
    public string? LocationEligibilityNote { get; init; }
    public IReadOnlyList<string> DeterministicUnknownRequirements { get; init; } = [];
    public IReadOnlyList<string> DeterministicRisks { get; init; } = [];
}

public sealed class CandidateSkillContext
{
    public required string Name { get; init; }
    public required bool IsCore { get; init; }
    public required decimal YearsOfExperience { get; init; }
    public required string ProficiencyLevel { get; init; }
}

public sealed class JobContext
{
    public required Guid JobId { get; init; }
    public required string Title { get; init; }
    public required string Company { get; init; }
    public string? Location { get; init; }
    public required WorkMode WorkMode { get; init; }
    public required string Description { get; init; }
    public decimal? SalaryMin { get; init; }
    public decimal? SalaryMax { get; init; }
    public string? Currency { get; init; }
    public required int DeterministicScore { get; init; }
    public required MatchDecision DeterministicDecision { get; init; }
    public required IReadOnlyList<string> DeterministicMatchingSkills { get; init; }
    public required IReadOnlyList<string> DeterministicMissingSkills { get; init; }
    public bool IsBlocked { get; init; }
    public string? BlockReason { get; init; }
}

public sealed class JobAiAnalysisResult
{
    public int FitScore { get; init; }
    public MatchDecision Recommendation { get; init; }
    public string Summary { get; init; } = string.Empty;
    public IReadOnlyList<string> StrongMatches { get; init; } = [];
    public IReadOnlyList<string> MissingSkills { get; init; } = [];
    public IReadOnlyList<string> Blockers { get; init; } = [];
    public IReadOnlyList<string> Risks { get; init; } = [];
    public string SeniorityFit { get; init; } = "Unknown";
    public string LocationFit { get; init; } = "Unknown";
    public string SalaryFit { get; init; } = "Unknown";
    public double Confidence { get; init; }
    public int? PromptTokens { get; init; }
    public int? CompletionTokens { get; init; }
    public int? TotalTokens { get; init; }
    public decimal? EstimatedCost { get; init; }
    public long DurationMs { get; init; }
    public AiAnalysisStatus Status { get; init; }
    public string? ErrorMessage { get; init; }
    public string? RawResponse { get; init; }
    public string Provider { get; init; } = string.Empty;
    public string Model { get; init; } = string.Empty;
}

public interface IJobAiAnalyzer
{
    Task<JobAiAnalysisResult> AnalyzeAsync(
        CandidateProfileContext candidate,
        JobContext job,
        CancellationToken cancellationToken = default);
}
