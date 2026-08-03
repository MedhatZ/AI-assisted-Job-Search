using JobAgent.Application.Common;
using JobAgent.Application.DTOs;
using JobAgent.Application.Interfaces;
using JobAgent.Application.Matching;
using JobAgent.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using ApplicationEntity = JobAgent.Domain.Entities.Application;

namespace JobAgent.Application.Services;

public sealed class JobService : IJobService
{
    private readonly IAppDbContext _db;
    private readonly IJobMatchingService _matchingService;
    private readonly IJobMatchHybridService _jobMatchHybrid;
    private readonly IHybridMatchingService _hybridMatching;

    public JobService(
        IAppDbContext db,
        IJobMatchingService matchingService,
        IJobMatchHybridService jobMatchHybrid,
        IHybridMatchingService hybridMatching)
    {
        _db = db;
        _matchingService = matchingService;
        _jobMatchHybrid = jobMatchHybrid;
        _hybridMatching = hybridMatching;
    }

    public async Task<PagedResult<JobListItemDto>> ListAsync(JobQuery query, CancellationToken cancellationToken = default)
    {
        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);

        var jobs = _db.Jobs.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(query.Source))
        {
            jobs = jobs.Where(j => j.Source == query.Source);
        }

        if (!string.IsNullOrWhiteSpace(query.Company))
        {
            jobs = jobs.Where(j => j.Company.ToLower().Contains(query.Company.ToLower()));
        }

        if (query.WorkMode.HasValue)
        {
            jobs = jobs.Where(j => j.WorkMode == query.WorkMode);
        }

        if (query.DiscoveredFrom.HasValue)
        {
            jobs = jobs.Where(j => j.DiscoveredAt >= query.DiscoveredFrom);
        }

        if (query.DiscoveredTo.HasValue)
        {
            jobs = jobs.Where(j => j.DiscoveredAt <= query.DiscoveredTo);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLower();
            jobs = jobs.Where(j =>
                j.Title.ToLower().Contains(term) ||
                j.Company.ToLower().Contains(term) ||
                (j.Location != null && j.Location.ToLower().Contains(term)));
        }

        var profile = await _db.CandidateProfiles.AsNoTracking().OrderBy(p => p.CreatedAt).FirstOrDefaultAsync(cancellationToken);
        var profileId = profile?.Id;

        var matches = _db.JobMatches.AsNoTracking().AsQueryable();
        if (profileId.HasValue)
        {
            matches = matches.Where(m => m.CandidateProfileId == profileId);
        }

        if (query.Decision.HasValue)
        {
            matches = matches.Where(m => m.Decision == query.Decision);
        }

        if (query.MinimumScore.HasValue)
        {
            matches = matches.Where(m => m.Score >= query.MinimumScore);
        }

        if (query.MinimumDeterministicScore.HasValue)
        {
            matches = matches.Where(m => m.DeterministicScore >= query.MinimumDeterministicScore);
        }

        if (query.MinimumAiScore.HasValue)
        {
            matches = matches.Where(m => m.AiFitScore != null && m.AiFitScore >= query.MinimumAiScore);
        }

        if (query.AiAnalyzed == true)
        {
            matches = matches.Where(m => m.LatestAiAnalysisId != null);
        }
        else if (query.AiAnalyzed == false)
        {
            matches = matches.Where(m => m.LatestAiAnalysisId == null);
        }

        matches = query.Relevance switch
        {
            JobRelevanceFilter.RelevantOnly => matches.Where(m => m.Relevance == JobCandidateRelevance.Relevant),
            JobRelevanceFilter.IrrelevantOnly => matches.Where(m => m.Relevance == JobCandidateRelevance.Irrelevant),
            _ => matches
        };

        var applications = _db.Applications.AsNoTracking().AsQueryable();
        if (profileId.HasValue)
        {
            applications = applications.Where(a => a.CandidateProfileId == profileId);
        }

        var joined =
            from job in jobs
            join match in matches on job.Id equals match.JobId into matchGroup
            from match in matchGroup.DefaultIfEmpty()
            join app in applications on job.Id equals app.JobId into appGroup
            from app in appGroup.DefaultIfEmpty()
            select new { job, match, app };

        if (query.Decision.HasValue || query.MinimumScore.HasValue ||
            query.MinimumDeterministicScore.HasValue || query.MinimumAiScore.HasValue ||
            query.AiAnalyzed.HasValue || query.Relevance != JobRelevanceFilter.All)
        {
            joined = joined.Where(x => x.match != null);
        }

        var total = await joined.CountAsync(cancellationToken);

        var ordered = (query.SortBy?.ToLowerInvariant()) switch
        {
            "score" or "finalscore" => query.SortDesc
                ? joined.OrderByDescending(x => x.match != null ? x.match.Score : -1)
                : joined.OrderBy(x => x.match != null ? x.match.Score : int.MaxValue),
            "aiscore" => query.SortDesc
                ? joined.OrderByDescending(x => x.match != null ? x.match.AiFitScore : -1)
                : joined.OrderBy(x => x.match != null ? x.match.AiFitScore : int.MaxValue),
            "deterministic" => query.SortDesc
                ? joined.OrderByDescending(x => x.match != null ? x.match.DeterministicScore : -1)
                : joined.OrderBy(x => x.match != null ? x.match.DeterministicScore : int.MaxValue),
            _ => joined.OrderByDescending(x => x.job.DiscoveredAt)
        };

        var items = await ordered
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(x => new JobListItemDto(
                x.job.Id,
                x.job.Title,
                x.job.Company,
                x.job.Location,
                x.job.WorkMode,
                x.job.Source,
                x.match != null ? x.match.Score : null,
                x.match != null ? x.match.DeterministicScore : null,
                x.match != null ? x.match.AiFitScore : null,
                x.match != null ? x.match.Decision : null,
                x.app != null ? x.app.Status : null,
                x.match != null && x.match.LatestAiAnalysisId != null,
                x.job.DiscoveredAt,
                x.match != null ? x.match.Relevance : null,
                x.match != null ? x.match.RelevanceReason : null))
            .ToListAsync(cancellationToken);

        return new PagedResult<JobListItemDto>(items, page, pageSize, total);
    }

    public async Task<JobDetailDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var job = await _db.Jobs.AsNoTracking().FirstOrDefaultAsync(j => j.Id == id, cancellationToken);
        if (job is null)
        {
            return null;
        }

        var profile = await _db.CandidateProfiles.AsNoTracking().OrderBy(p => p.CreatedAt).FirstOrDefaultAsync(cancellationToken);
        JobMatchDto? matchDto = null;
        ApplicationDto? appDto = null;
        JobAiAnalysisDto? aiDto = null;

        if (profile is not null)
        {
            var match = await _db.JobMatches.AsNoTracking()
                .FirstOrDefaultAsync(m => m.JobId == id && m.CandidateProfileId == profile.Id, cancellationToken);
            if (match is not null)
            {
                matchDto = MapMatch(match);

                if (match.LatestAiAnalysisId.HasValue)
                {
                    var ai = await _db.JobAiAnalyses.AsNoTracking()
                        .FirstOrDefaultAsync(a => a.Id == match.LatestAiAnalysisId, cancellationToken);
                    if (ai is not null)
                    {
                        aiDto = JobDiscoveryService.MapAi(ai);
                    }
                }
                else
                {
                    var latest = await _db.JobAiAnalyses.AsNoTracking()
                        .Where(a => a.JobId == id && a.CandidateProfileId == profile.Id)
                        .OrderByDescending(a => a.CreatedAt)
                        .FirstOrDefaultAsync(cancellationToken);
                    if (latest is not null)
                    {
                        aiDto = JobDiscoveryService.MapAi(latest);
                    }
                }
            }

            var app = await _db.Applications.AsNoTracking()
                .FirstOrDefaultAsync(a => a.JobId == id && a.CandidateProfileId == profile.Id, cancellationToken);
            if (app is not null)
            {
                appDto = new ApplicationDto(
                    app.Id,
                    app.JobId,
                    app.Status,
                    app.CreatedAt,
                    app.UpdatedAt,
                    app.Provider,
                    app.SelectedCvId,
                    app.ReadyForSubmitAt,
                    app.AppliedAt,
                    app.FailureCode,
                    app.FailureMessage);
            }
        }

        return new JobDetailDto(
            job.Id,
            job.ExternalId,
            job.Source,
            job.Title,
            job.Company,
            job.Location,
            job.WorkMode,
            job.Description,
            job.ApplicationUrl,
            job.SalaryMin,
            job.SalaryMax,
            job.Currency,
            job.PostedAt,
            job.DiscoveredAt,
            matchDto,
            appDto,
            aiDto);
    }

    public async Task<JobMatchDto> RematchAsync(Guid jobId, CancellationToken cancellationToken = default)
    {
        var job = await _db.Jobs.FirstOrDefaultAsync(j => j.Id == jobId, cancellationToken)
            ?? throw new NotFoundException($"Job '{jobId}' was not found.");

        var profile = await _db.CandidateProfiles
            .Include(p => p.Skills)
            .ThenInclude(s => s.Skill)
            .OrderBy(p => p.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException("Candidate profile not found.");

        var existing = await _db.JobMatches
            .FirstOrDefaultAsync(m => m.JobId == jobId && m.CandidateProfileId == profile.Id, cancellationToken);

        if (existing?.IsManualOverride == true)
        {
            throw new ConflictException("Cannot rematch a job with a manual decision override.");
        }

        var deterministic = await _matchingService.EvaluateAsync(profile, job, cancellationToken);
        var analysis = await _jobMatchHybrid.ResolveStoredAnalysisAsync(
            jobId,
            profile.Id,
            existing?.LatestAiAnalysisId,
            cancellationToken);
        var hybrid = _jobMatchHybrid.CombineWithStoredAi(deterministic, analysis);
        var now = DateTime.UtcNow;

        if (existing is null)
        {
            existing = new Domain.Entities.JobMatch
            {
                Id = Guid.NewGuid(),
                JobId = job.Id,
                CandidateProfileId = profile.Id,
                CreatedAt = now
            };
            _db.JobMatches.Add(existing);
        }

        _jobMatchHybrid.ApplyHybridToMatch(existing, hybrid, analysis?.Id);

        var app = await _db.Applications
            .FirstOrDefaultAsync(a => a.JobId == jobId && a.CandidateProfileId == profile.Id, cancellationToken);
        if (app is not null)
        {
            app.Status = MapDecisionToStatus(hybrid.Decision);
            app.UpdatedAt = now;
        }

        await _db.SaveChangesAsync(cancellationToken);
        return MapMatch(existing);
    }

    public async Task<JobDetailDto> UpdateDecisionAsync(
        Guid jobId,
        UpdateJobDecisionRequest request,
        CancellationToken cancellationToken = default)
    {
        var profile = await _db.CandidateProfiles.OrderBy(p => p.CreatedAt).FirstOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException("Candidate profile not found.");

        var match = await _db.JobMatches
            .FirstOrDefaultAsync(m => m.JobId == jobId && m.CandidateProfileId == profile.Id, cancellationToken)
            ?? throw new NotFoundException($"Match for job '{jobId}' was not found.");

        match.Decision = request.Decision;
        match.IsManualOverride = true;
        match.Explanation = $"{match.Explanation}{Environment.NewLine}{Environment.NewLine}Manual decision override: {request.Decision}";
        match.UpdatedAt = DateTime.UtcNow;

        var app = await _db.Applications
            .FirstOrDefaultAsync(a => a.JobId == jobId && a.CandidateProfileId == profile.Id, cancellationToken);

        if (app is null)
        {
            app = new ApplicationEntity
            {
                Id = Guid.NewGuid(),
                JobId = jobId,
                CandidateProfileId = profile.Id,
                CreatedAt = DateTime.UtcNow
            };
            _db.Applications.Add(app);
        }

        app.Status = MapDecisionToStatus(request.Decision);
        app.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync(cancellationToken);

        var detail = await GetByIdAsync(jobId, cancellationToken);
        return detail!;
    }

    public async Task<int> DeleteBySourceAsync(string source, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(source))
        {
            throw new ValidationAppException("Source is required.");
        }

        var normalized = source.Trim();
        var jobs = await _db.Jobs
            .Where(j => j.Source.ToLower() == normalized.ToLower())
            .ToListAsync(cancellationToken);

        if (jobs.Count == 0)
        {
            return 0;
        }

        _db.Jobs.RemoveRange(jobs);
        await _db.SaveChangesAsync(cancellationToken);
        return jobs.Count;
    }

    public async Task<int> RecalculateDecisionsAsync(CancellationToken cancellationToken = default)
    {
        var matches = await _db.JobMatches
            .Where(m => !m.IsManualOverride)
            .ToListAsync(cancellationToken);

        var updated = 0;
        var now = DateTime.UtcNow;
        foreach (var match in matches)
        {
            var decision = _hybridMatching.Decide(match.Score, match.IsBlocked);
            if (match.Decision == decision)
            {
                continue;
            }

            match.Decision = decision;
            match.UpdatedAt = now;
            updated++;

            var app = await _db.Applications
                .FirstOrDefaultAsync(
                    a => a.JobId == match.JobId && a.CandidateProfileId == match.CandidateProfileId,
                    cancellationToken);
            if (app is not null)
            {
                app.Status = MapDecisionToStatus(decision);
                app.UpdatedAt = now;
            }
        }

        await _db.SaveChangesAsync(cancellationToken);
        return updated;
    }

    private static JobMatchDto MapMatch(Domain.Entities.JobMatch match) =>
        new(
            match.Id,
            match.JobId,
            match.Score,
            match.DeterministicScore,
            match.AiFitScore,
            match.AiConfidence,
            match.Decision,
            match.Explanation,
            match.MatchingSkills,
            match.MissingSkills,
            match.IsBlocked,
            match.BlockReason,
            match.IsManualOverride,
            match.CreatedAt,
            match.UpdatedAt);

    private static ApplicationStatus MapDecisionToStatus(MatchDecision decision) =>
        decision switch
        {
            MatchDecision.Apply => ApplicationStatus.Qualified,
            MatchDecision.Review => ApplicationStatus.NeedsReview,
            _ => ApplicationStatus.Skipped
        };
}
