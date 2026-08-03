using JobAgent.Application.Interfaces;
using JobAgent.Application.Matching;
using JobAgent.Domain.Entities;
using JobAgent.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace JobAgent.Application.Services;

public interface IJobRelevanceService
{
    Task<JobRelevanceReevaluationSummary> ReevaluateAllAsync(CancellationToken cancellationToken = default);
    Task<JobRelevanceResult> EvaluateAsync(CandidateProfile profile, Job job, CancellationToken cancellationToken = default);
}

public sealed record JobRelevanceReevaluationSummary(
    int TotalDiscovered,
    int Relevant,
    int Irrelevant,
    int Apply,
    int Review,
    int Skipped,
    int RejectedByLocation = 0,
    int RejectedByStack = 0,
    int RejectedByRoleFamily = 0,
    int AiCandidates = 0);

public sealed class JobRelevanceService : IJobRelevanceService
{
    private readonly IAppDbContext _db;
    private readonly IJobRelevanceEvaluator _evaluator;
    private readonly IJobMatchingService _matching;
    private readonly IJobMatchHybridService _hybrid;
    private readonly ILogger<JobRelevanceService> _logger;

    public JobRelevanceService(
        IAppDbContext db,
        IJobRelevanceEvaluator evaluator,
        IJobMatchingService matching,
        IJobMatchHybridService hybrid,
        ILogger<JobRelevanceService> logger)
    {
        _db = db;
        _evaluator = evaluator;
        _matching = matching;
        _hybrid = hybrid;
        _logger = logger;
    }

    public async Task<JobRelevanceResult> EvaluateAsync(
        CandidateProfile profile,
        Job job,
        CancellationToken cancellationToken = default)
    {
        var profiles = await _db.JobSearchProfiles.AsNoTracking()
            .Where(p => p.Enabled)
            .ToListAsync(cancellationToken);
        return _evaluator.Evaluate(profile, job, profiles);
    }

    public async Task<JobRelevanceReevaluationSummary> ReevaluateAllAsync(CancellationToken cancellationToken = default)
    {
        var profile = await _db.CandidateProfiles
            .Include(p => p.Skills)
            .ThenInclude(s => s.Skill)
            .OrderBy(p => p.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new Common.NotFoundException("Candidate profile not found.");

        var searchProfiles = await _db.JobSearchProfiles.AsNoTracking()
            .Where(p => p.Enabled)
            .ToListAsync(cancellationToken);

        var jobs = await _db.Jobs.ToListAsync(cancellationToken);
        var apply = 0;
        var review = 0;
        var skipped = 0;
        var relevant = 0;
        var irrelevant = 0;
        var rejectedLocation = 0;
        var rejectedStack = 0;
        var rejectedRole = 0;
        var aiCandidates = 0;

        foreach (var job in jobs)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var relevance = _evaluator.Evaluate(profile, job, searchProfiles);
            if (relevance.Status == JobCandidateRelevance.Relevant) relevant++;
            else
            {
                irrelevant++;
                switch (relevance.RejectionCategory)
                {
                    case "Location": rejectedLocation++; break;
                    case "Stack":
                    case "ExcludedKeyword":
                        rejectedStack++;
                        break;
                    case "RoleFamily": rejectedRole++; break;
                }
            }

            var match = await _db.JobMatches
                .FirstOrDefaultAsync(m => m.JobId == job.Id && m.CandidateProfileId == profile.Id, cancellationToken);

            var now = DateTime.UtcNow;
            if (match is null)
            {
                match = new JobMatch
                {
                    Id = Guid.NewGuid(),
                    JobId = job.Id,
                    CandidateProfileId = profile.Id,
                    CreatedAt = now
                };
                _db.JobMatches.Add(match);
            }

            match.Relevance = relevance.Status;
            match.RelevanceReason = relevance.Reason;
            match.UpdatedAt = now;

            if (relevance.Status == JobCandidateRelevance.Irrelevant)
            {
                match.Score = 0;
                match.DeterministicScore = 0;
                match.AiFitScore = null;
                match.AiConfidence = null;
                match.Decision = MatchDecision.Skip;
                match.Explanation = $"Irrelevant: {relevance.Reason}";
                match.MatchingSkills = [];
                match.MissingSkills = [];
                match.IsBlocked = true;
                match.BlockReason = relevance.Reason;
                skipped++;
                continue;
            }

            if (match.IsManualOverride)
                continue;

            var deterministic = await _matching.EvaluateAsync(profile, job, cancellationToken);
            var analysis = await _hybrid.ResolveStoredAnalysisAsync(
                job.Id,
                profile.Id,
                match.LatestAiAnalysisId,
                cancellationToken);
            var hybridResult = _hybrid.CombineWithStoredAi(deterministic, analysis);
            _hybrid.ApplyHybridToMatch(match, hybridResult, analysis?.Id);

            if (deterministic.Score >= 60 && PrimaryStackAnalyzer.HasDotNetPrimaryEvidence(job.Title, job.Description))
                aiCandidates++;

            switch (hybridResult.Decision)
            {
                case MatchDecision.Apply: apply++; break;
                case MatchDecision.Review: review++; break;
                default: skipped++; break;
            }
        }

        await _db.SaveChangesAsync(cancellationToken);
        _logger.LogInformation(
            "RelevanceReevaluationCompleted Total={Total} Relevant={Relevant} Irrelevant={Irrelevant} Apply={Apply} Review={Review} Loc={Loc} Stack={Stack} Role={Role}",
            jobs.Count, relevant, irrelevant, apply, review, rejectedLocation, rejectedStack, rejectedRole);

        return new JobRelevanceReevaluationSummary(
            jobs.Count, relevant, irrelevant, apply, review, skipped,
            rejectedLocation, rejectedStack, rejectedRole, aiCandidates);
    }
}
