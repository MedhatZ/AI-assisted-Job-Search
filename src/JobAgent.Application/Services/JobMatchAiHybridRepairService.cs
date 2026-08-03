using JobAgent.Application.Interfaces;
using JobAgent.Application.Matching;
using JobAgent.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace JobAgent.Application.Services;

public interface IJobMatchAiHybridRepairService
{
    Task<JobMatchAiHybridRepairSummary> RepairStaleMatchesAsync(CancellationToken cancellationToken = default);
}

public sealed record JobMatchAiHybridRepairSummary(
    int CandidatesChecked,
    int StaleMatchesFound,
    int Repaired,
    int SkippedManualOverride,
    int SkippedNoAnalysis);

public sealed class JobMatchAiHybridRepairService : IJobMatchAiHybridRepairService
{
    private readonly IAppDbContext _db;
    private readonly IJobMatchingService _matching;
    private readonly IJobMatchHybridService _hybrid;
    private readonly ILogger<JobMatchAiHybridRepairService> _logger;

    public JobMatchAiHybridRepairService(
        IAppDbContext db,
        IJobMatchingService matching,
        IJobMatchHybridService hybrid,
        ILogger<JobMatchAiHybridRepairService> logger)
    {
        _db = db;
        _matching = matching;
        _hybrid = hybrid;
        _logger = logger;
    }

    public async Task<JobMatchAiHybridRepairSummary> RepairStaleMatchesAsync(CancellationToken cancellationToken = default)
    {
        var profile = await _db.CandidateProfiles
            .Include(p => p.Skills)
            .ThenInclude(s => s.Skill)
            .OrderBy(p => p.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new Common.NotFoundException("Candidate profile not found.");

        var matches = await _db.JobMatches
            .Where(m => m.CandidateProfileId == profile.Id)
            .ToListAsync(cancellationToken);

        var repaired = 0;
        var stale = 0;
        var skippedManual = 0;
        var skippedNoAnalysis = 0;

        foreach (var match in matches)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (match.IsManualOverride)
            {
                skippedManual++;
                continue;
            }

            var analysis = await _hybrid.ResolveStoredAnalysisAsync(
                match.JobId,
                profile.Id,
                match.LatestAiAnalysisId,
                cancellationToken);
            if (analysis is null)
            {
                skippedNoAnalysis++;
                continue;
            }

            var job = await _db.Jobs.FirstOrDefaultAsync(j => j.Id == match.JobId, cancellationToken);
            if (job is null)
            {
                continue;
            }

            var deterministic = await _matching.EvaluateAsync(profile, job, cancellationToken);
            var hybrid = _hybrid.CombineWithStoredAi(deterministic, analysis);
            if (!NeedsRepair(match, analysis, hybrid))
            {
                continue;
            }

            stale++;
            _hybrid.ApplyHybridToMatch(match, hybrid, analysis.Id);
            repaired++;
        }

        await _db.SaveChangesAsync(cancellationToken);
        _logger.LogInformation(
            "JobMatchAiHybridRepairCompleted Checked={Checked} Stale={Stale} Repaired={Repaired}",
            matches.Count, stale, repaired);

        return new JobMatchAiHybridRepairSummary(
            matches.Count,
            stale,
            repaired,
            skippedManual,
            skippedNoAnalysis);
    }

    internal static bool NeedsRepair(JobMatch match, JobAiAnalysis analysis, HybridMatchResult hybrid) =>
        match.LatestAiAnalysisId != analysis.Id
        || match.AiFitScore != hybrid.AiFitScore
        || match.AiConfidence != hybrid.AiConfidence
        || match.Score != hybrid.FinalScore
        || match.DeterministicScore != hybrid.DeterministicScore
        || match.Decision != hybrid.Decision
        || match.IsBlocked != hybrid.IsBlocked;
}
