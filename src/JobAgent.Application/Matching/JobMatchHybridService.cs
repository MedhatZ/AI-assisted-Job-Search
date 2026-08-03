using JobAgent.Application.Ai;
using JobAgent.Application.Interfaces;
using JobAgent.Domain.Entities;
using JobAgent.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace JobAgent.Application.Matching;

public interface IJobMatchHybridService
{
    JobAiAnalysisResult? ToAnalysisResult(JobAiAnalysis? analysis);

    Task<JobAiAnalysis?> ResolveStoredAnalysisAsync(
        Guid jobId,
        Guid candidateProfileId,
        Guid? preferredAnalysisId,
        CancellationToken cancellationToken = default);

    HybridMatchResult CombineWithStoredAi(JobMatchResult deterministic, JobAiAnalysis? analysis);

    void ApplyHybridToMatch(JobMatch match, HybridMatchResult hybrid, Guid? analysisId);
}

public sealed class JobMatchHybridService : IJobMatchHybridService
{
    private readonly IHybridMatchingService _hybridMatching;
    private readonly IAppDbContext _db;

    public JobMatchHybridService(IHybridMatchingService hybridMatching, IAppDbContext db)
    {
        _hybridMatching = hybridMatching;
        _db = db;
    }

    public JobAiAnalysisResult? ToAnalysisResult(JobAiAnalysis? analysis)
    {
        if (analysis is not { Status: AiAnalysisStatus.Succeeded })
        {
            return null;
        }

        return new JobAiAnalysisResult
        {
            FitScore = analysis.FitScore,
            Recommendation = analysis.Recommendation,
            Summary = analysis.Summary,
            StrongMatches = analysis.StrongMatches,
            MissingSkills = analysis.MissingSkills,
            Blockers = analysis.Blockers,
            Risks = analysis.Risks,
            SeniorityFit = analysis.SeniorityFit,
            LocationFit = analysis.LocationFit,
            SalaryFit = analysis.SalaryFit,
            Confidence = analysis.Confidence,
            PromptTokens = analysis.PromptTokens,
            CompletionTokens = analysis.CompletionTokens,
            TotalTokens = analysis.TotalTokens,
            EstimatedCost = analysis.EstimatedCost,
            DurationMs = analysis.DurationMs,
            Status = analysis.Status,
            ErrorMessage = analysis.ErrorMessage,
            RawResponse = analysis.RawResponse,
            Provider = analysis.Provider,
            Model = analysis.Model
        };
    }

    public async Task<JobAiAnalysis?> ResolveStoredAnalysisAsync(
        Guid jobId,
        Guid candidateProfileId,
        Guid? preferredAnalysisId,
        CancellationToken cancellationToken = default)
    {
        if (preferredAnalysisId is Guid analysisId)
        {
            var preferred = await QuerySucceeded(jobId, candidateProfileId)
                .FirstOrDefaultAsync(a => a.Id == analysisId, cancellationToken);
            if (preferred is not null)
            {
                return preferred;
            }
        }

        return await QuerySucceeded(jobId, candidateProfileId)
            .OrderByDescending(a => a.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public HybridMatchResult CombineWithStoredAi(JobMatchResult deterministic, JobAiAnalysis? analysis) =>
        _hybridMatching.Combine(deterministic, ToAnalysisResult(analysis));

    public void ApplyHybridToMatch(JobMatch match, HybridMatchResult hybrid, Guid? analysisId)
    {
        if (match.IsManualOverride)
        {
            return;
        }

        match.Score = hybrid.FinalScore;
        match.DeterministicScore = hybrid.DeterministicScore;
        match.AiFitScore = hybrid.AiFitScore;
        match.AiConfidence = hybrid.AiConfidence;
        match.Decision = hybrid.Decision;
        match.Explanation = hybrid.Explanation;
        match.MatchingSkills = hybrid.MatchingSkills.ToList();
        match.MissingSkills = hybrid.MissingSkills.ToList();
        match.IsBlocked = hybrid.IsBlocked;
        match.BlockReason = hybrid.BlockReason;
        match.LatestAiAnalysisId = analysisId ?? match.LatestAiAnalysisId;
        match.UpdatedAt = DateTime.UtcNow;
    }

    private IQueryable<JobAiAnalysis> QuerySucceeded(Guid jobId, Guid candidateProfileId) =>
        _db.JobAiAnalyses.AsNoTracking()
            .Where(a => a.JobId == jobId
                        && a.CandidateProfileId == candidateProfileId
                        && a.Status == AiAnalysisStatus.Succeeded);
}
