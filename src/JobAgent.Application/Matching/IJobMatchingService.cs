using JobAgent.Domain.Entities;
using JobAgent.Domain.Enums;

namespace JobAgent.Application.Matching;

public sealed class JobMatchResult
{
    public int Score { get; init; }
    public MatchDecision Decision { get; init; }
    public string Explanation { get; init; } = string.Empty;
    public IReadOnlyList<string> MatchingSkills { get; init; } = [];
    /// <summary>Job-required skills/technologies the candidate does not have.</summary>
    public IReadOnlyList<string> MissingSkills { get; init; } = [];
    /// <summary>Job requirements that cannot be confirmed from candidate facts (language, degree, etc.).</summary>
    public IReadOnlyList<string> UnknownRequirements { get; init; } = [];
    /// <summary>Soft risks (overqualification, undisclosed salary) — not hard blockers.</summary>
    public IReadOnlyList<string> Risks { get; init; } = [];
    /// <summary>Deterministic location eligibility note shared with AI.</summary>
    public string? LocationFitNote { get; init; }
    /// <summary>All candidate skill names (for AI/hybrid missing-skill sanitization).</summary>
    public IReadOnlyList<string> CandidateSkillNames { get; init; } = [];
    public bool IsBlocked { get; init; }
    public string? BlockReason { get; init; }
}

public interface IJobMatchingService
{
    Task<JobMatchResult> EvaluateAsync(
        CandidateProfile profile,
        Job job,
        CancellationToken cancellationToken = default);
}
