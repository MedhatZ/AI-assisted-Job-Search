using JobAgent.Application.DTOs;
using JobAgent.Application.Interfaces;
using JobAgent.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace JobAgent.Application.Services;

public sealed class DashboardService : IDashboardService
{
    private readonly IAppDbContext _db;

    public DashboardService(IAppDbContext db)
    {
        _db = db;
    }

    public async Task<DashboardMetricsDto> GetMetricsAsync(CancellationToken cancellationToken = default)
    {
        var jobsFound = await _db.Jobs.CountAsync(cancellationToken);
        var today = DateTime.UtcNow.Date;
        var weekStart = today.AddDays(-(int)today.DayOfWeek);
        var jobsToday = await _db.Jobs.CountAsync(j => j.DiscoveredAt >= today, cancellationToken);
        var jobsWeek = await _db.Jobs.CountAsync(j => j.DiscoveredAt >= weekStart, cancellationToken);

        var aiAnalyzed = await _db.JobAiAnalyses.CountAsync(a => a.Status == AiAnalysisStatus.Succeeded, cancellationToken);
        var aiFailures = await _db.JobAiAnalyses.CountAsync(a => a.Status == AiAnalysisStatus.Failed, cancellationToken);

        var analysesToday = await _db.AiUsageRecords.CountAsync(r => r.RequestedAt >= today, cancellationToken);
        var tokensToday = await _db.AiUsageRecords
            .Where(r => r.RequestedAt >= today && r.TotalTokens != null)
            .SumAsync(r => r.TotalTokens ?? 0, cancellationToken);
        var costToday = await _db.AiUsageRecords
            .Where(r => r.RequestedAt >= today && r.EstimatedCost != null)
            .SumAsync(r => r.EstimatedCost ?? 0, cancellationToken);

        var profile = await _db.CandidateProfiles.AsNoTracking()
            .OrderBy(p => p.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

        if (profile is null)
        {
            return new DashboardMetricsDto(
                jobsFound, 0, 0, 0, 0,
                jobsToday, jobsWeek, aiAnalyzed, aiFailures, null,
                analysesToday, tokensToday, costToday == 0 ? null : costToday,
                jobsFound, 0, 0);
        }

        var matches = _db.JobMatches.AsNoTracking()
            .Where(m => m.CandidateProfileId == profile.Id);

        var relevantJobs = await matches.CountAsync(m => m.Relevance == JobCandidateRelevance.Relevant, cancellationToken);
        var irrelevantJobs = await matches.CountAsync(m => m.Relevance == JobCandidateRelevance.Irrelevant, cancellationToken);
        var apply = await matches.CountAsync(m => m.Relevance == JobCandidateRelevance.Relevant && m.Decision == MatchDecision.Apply, cancellationToken);
        var needReview = await matches.CountAsync(m => m.Relevance == JobCandidateRelevance.Relevant && m.Decision == MatchDecision.Review, cancellationToken);
        var skipped = await matches.CountAsync(m => m.Decision == MatchDecision.Skip, cancellationToken);
        var qualified = await _db.Applications.AsNoTracking()
            .CountAsync(a => a.CandidateProfileId == profile.Id &&
                             (a.Status == ApplicationStatus.Qualified || a.Status == ApplicationStatus.NeedsReview),
                cancellationToken);

        double? avgScore = null;
        var relevantMatches = matches.Where(m => m.Relevance == JobCandidateRelevance.Relevant);
        if (await relevantMatches.AnyAsync(cancellationToken))
        {
            avgScore = await relevantMatches.AverageAsync(m => (double)m.Score, cancellationToken);
        }

        return new DashboardMetricsDto(
            jobsFound, qualified, apply, needReview, skipped,
            jobsToday, jobsWeek, aiAnalyzed, aiFailures, avgScore,
            analysesToday, tokensToday, costToday == 0 ? null : costToday,
            jobsFound, relevantJobs, irrelevantJobs);
    }
}

public sealed class DiscoveryHistoryService : IDiscoveryHistoryService
{
    private readonly IAppDbContext _db;

    public DiscoveryHistoryService(IAppDbContext db) => _db = db;

    public async Task<IReadOnlyList<DiscoveryRunDto>> ListAsync(int take = 20, CancellationToken cancellationToken = default)
    {
        take = Math.Clamp(take, 1, 100);
        var runs = await _db.DiscoveryRuns.AsNoTracking()
            .Include(r => r.ProviderRuns)
            .Include(r => r.QueryRuns)
            .OrderByDescending(r => r.StartedAt)
            .Take(take)
            .ToListAsync(cancellationToken);

        return runs.Select(Map).ToList();
    }

    public async Task<DiscoveryRunDto?> GetAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var run = await _db.DiscoveryRuns.AsNoTracking()
            .Include(r => r.ProviderRuns)
            .Include(r => r.QueryRuns)
            .FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
        return run is null ? null : Map(run);
    }

    private static DiscoveryRunDto Map(Domain.Entities.DiscoveryRun run) =>
        new(
            run.Id,
            run.StartedAt,
            run.CompletedAt,
            run.Status,
            run.TriggeredBy,
            run.ProvidersAttempted,
            run.JobsFound,
            run.NewJobs,
            run.Duplicates,
            run.AiAnalyzed,
            run.ApplyCount,
            run.ReviewCount,
            run.SkipCount,
            run.ErrorSummary,
            run.ProviderRuns
                .OrderBy(p => p.StartedAt)
                .Select(p => new ProviderDiscoveryStatsDtoNamed(
                    p.ProviderName, p.Found, p.NewJobs, p.Duplicates, p.Failed, p.ErrorMessage,
                    p.SourceKind, p.DuplicatesPreRelevance, p.DotNetEvidence, p.GeoEligible,
                    p.Relevant, p.AiCandidates, p.ApiCalls, p.QueriesExecuted, p.DurationMs))
                .ToList(),
            run.DuplicatesPreRelevance,
            run.ApiCalls,
            run.QueriesExecuted,
            run.DotNetEvidence,
            run.GeoEligible,
            run.RelevantCount,
            run.QueryRuns
                .OrderByDescending(q => q.Fetched)
                .Select(q => new DiscoveryQueryStatsDto(
                    q.ProviderName, q.Family, q.Term, q.GeoLabel, q.ProfileName, q.Fetched, q.UniqueNew,
                    q.DotNetEvidence, q.GeoEligible, q.Relevant, q.ApiCalls, q.DurationMs, q.Failed, q.ErrorMessage))
                .ToList());
}

public sealed class AiUsageService : IAiUsageService
{
    private readonly IAppDbContext _db;

    public AiUsageService(IAppDbContext db) => _db = db;

    public async Task<AiUsageSummaryDto> GetSummaryAsync(CancellationToken cancellationToken = default)
    {
        var today = DateTime.UtcNow.Date;
        var todayRecords = _db.AiUsageRecords.AsNoTracking().Where(r => r.RequestedAt >= today);
        var all = _db.AiUsageRecords.AsNoTracking();

        return new AiUsageSummaryDto(
            await todayRecords.CountAsync(cancellationToken),
            await all.CountAsync(cancellationToken),
            await todayRecords.Where(r => r.TotalTokens != null).SumAsync(r => r.TotalTokens ?? 0, cancellationToken),
            await all.Where(r => r.TotalTokens != null).SumAsync(r => r.TotalTokens ?? 0, cancellationToken),
            await todayRecords.Where(r => r.EstimatedCost != null).SumAsync(r => (decimal?)r.EstimatedCost, cancellationToken),
            await all.Where(r => r.EstimatedCost != null).SumAsync(r => (decimal?)r.EstimatedCost, cancellationToken),
            await todayRecords.CountAsync(r => !r.Success, cancellationToken),
            await all.CountAsync(r => !r.Success, cancellationToken));
    }
}

public sealed class SettingsService : ISettingsService
{
    private readonly Microsoft.Extensions.Options.IOptions<Options.JobDiscoveryOptions> _discovery;
    private readonly Microsoft.Extensions.Options.IOptions<Options.AiOptions> _ai;
    private readonly Microsoft.Extensions.Options.IOptions<Options.MatchingOptions> _matching;
    private readonly Microsoft.Extensions.Options.IOptions<Options.JobSourcesOptions> _sources;
    private readonly Microsoft.Extensions.Options.IOptions<Options.ApplicationAutomationOptions> _automation;

    public SettingsService(
        Microsoft.Extensions.Options.IOptions<Options.JobDiscoveryOptions> discovery,
        Microsoft.Extensions.Options.IOptions<Options.AiOptions> ai,
        Microsoft.Extensions.Options.IOptions<Options.MatchingOptions> matching,
        Microsoft.Extensions.Options.IOptions<Options.JobSourcesOptions> sources,
        Microsoft.Extensions.Options.IOptions<Options.ApplicationAutomationOptions> automation)
    {
        _discovery = discovery;
        _ai = ai;
        _matching = matching;
        _sources = sources;
        _automation = automation;
    }

    public Task<RuntimeSettingsDto> GetAsync(CancellationToken cancellationToken = default)
    {
        var d = _discovery.Value;
        var a = _ai.Value;
        var m = _matching.Value;
        var s = _sources.Value;
        var auto = _automation.Value;

        var dto = new RuntimeSettingsDto(
            new JobDiscoverySettingsDto(d.Enabled, d.Cron, d.Keywords, d.MaxResults),
            new AiSettingsDto(
                a.Enabled,
                a.Provider,
                a.Model,
                a.MinimumDeterministicScore,
                a.MaxJobsPerDiscoveryRun,
                a.MaxDailyAnalyses,
                !string.IsNullOrWhiteSpace(a.ApiKey)),
            new MatchingSettingsDto(m.ApplyThreshold, m.ReviewThreshold, m.DeterministicWeight, m.AiWeight),
            new JobSourcesSettingsDto(s.Mock.Enabled, s.Remotive.Enabled),
            new ApplicationAutomationSettingsDto(
                auto.Enabled,
                auto.DryRunByDefault,
                auto.AutoSubmitEnabled,
                auto.BackgroundExecutionEnabled,
                auto.AnswerConfidenceThreshold,
                auto.ScreenshotEnabled,
                auto.MaxConcurrentApplications));

        return Task.FromResult(dto);
    }
}
