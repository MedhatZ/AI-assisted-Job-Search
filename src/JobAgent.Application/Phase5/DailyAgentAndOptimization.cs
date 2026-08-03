using System.Text.Json;
using JobAgent.Application.DTOs;
using JobAgent.Application.Analytics;
using JobAgent.Application.Common;
using JobAgent.Application.Documents;
using JobAgent.Application.Interfaces;
using JobAgent.Application.JobSources;
using JobAgent.Application.Matching;
using JobAgent.Application.Phase6;
using JobAgent.Application.Security;
using JobAgent.Application.Normalization;
using JobAgent.Application.Options;
using JobAgent.Application.Queue;
using JobAgent.Application.Services;
using JobAgent.Domain.Entities;
using JobAgent.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace JobAgent.Application.Phase5;

public sealed record PriorityResult(double Score, IReadOnlyList<string> Factors);

public interface IJobPriorityService
{
    Task<PriorityResult> ScoreAsync(Guid jobId, CancellationToken cancellationToken = default);
}

public sealed class JobPriorityService : IJobPriorityService
{
    private readonly IAppDbContext _db;
    private readonly IAnalyticsService _analytics;
    private readonly IOptions<Phase5Options> _options;

    public JobPriorityService(IAppDbContext db, IAnalyticsService analytics, IOptions<Phase5Options> options)
    {
        _db = db;
        _analytics = analytics;
        _options = options;
    }

    public async Task<PriorityResult> ScoreAsync(Guid jobId, CancellationToken cancellationToken = default)
    {
        var job = await _db.Jobs.AsNoTracking().FirstOrDefaultAsync(j => j.Id == jobId, cancellationToken)
            ?? throw new NotFoundException($"Job '{jobId}' was not found.");
        var profile = await _db.CandidateProfiles.AsNoTracking().OrderBy(p => p.CreatedAt).FirstOrDefaultAsync(cancellationToken);
        var match = profile is null ? null : await _db.JobMatches.AsNoTracking()
            .FirstOrDefaultAsync(m => m.JobId == jobId && m.CandidateProfileId == profile.Id, cancellationToken);

        var factors = new List<string>();
        double score = 10;

        if (match is not null)
        {
            if (match.IsBlocked)
            {
                return new PriorityResult(0, [$"Blocked: {match.BlockReason}"]);
            }

            score += Math.Clamp(match.Score * 0.55, 0, 55);
            factors.Add($"Final match {match.Score}");
        }

        // Freshness
        var ageDays = (DateTime.UtcNow - (job.PostedAt ?? (job.FirstSeenAt == default ? job.DiscoveredAt : job.FirstSeenAt))).TotalDays;
        if (ageDays <= 2) { score += 12; factors.Add("Posted recently (0–2 days)"); }
        else if (ageDays <= 7) { score += 6; factors.Add("Posted within a week"); }
        else if (ageDays <= 14) { score += 2; factors.Add("Posted within 2 weeks"); }
        else { score -= 8; factors.Add("Older posting"); }

        if (job.AvailabilityStatus == JobAvailabilityStatus.Closed)
        {
            return new PriorityResult(0, ["Job closed"]);
        }

        if (job.TargetCompanyId is not null)
        {
            var company = await _db.TargetCompanies.AsNoTracking().FirstOrDefaultAsync(c => c.Id == job.TargetCompanyId, cancellationToken);
            if (company is not null)
            {
                score += company.Preferred ? 10 : 5;
                score += Math.Clamp(company.Priority / 20.0, 0, 5);
                factors.Add(company.Preferred ? "Preferred target company" : "Target company");
            }
        }

        if (job.SearchProfileId is not null)
        {
            var sp = await _db.JobSearchProfiles.AsNoTracking().FirstOrDefaultAsync(p => p.Id == job.SearchProfileId, cancellationToken);
            if (sp is not null)
            {
                score += Math.Clamp(sp.Priority / 20.0, 0, 5);
                factors.Add($"Search profile '{sp.Name}' priority {sp.Priority}");
            }
        }

        var minSample = Math.Max(1, _options.Value.AnalyticsMinimumSampleSize);
        var role = RoleCategoryNormalizer.Categorize(job.Title);
        var roles = await _analytics.GetRolesAsync(cancellationToken);
        var roleBucket = roles.FirstOrDefault(r => r.Key == role && r.Applications >= minSample && r.SampleMeaningful);
        if (roleBucket?.InterviewRate is double rr)
        {
            score += Math.Clamp(rr * 0.15, 0, 8);
            factors.Add($"Role '{role}' historical interview rate {rr}% (n={roleBucket.Applications})");
        }

        var sources = await _analytics.GetSourcesAsync(cancellationToken);
        var sourceBucket = sources.FirstOrDefault(s => s.Key == job.Source && s.Applications >= minSample && s.SampleMeaningful);
        if (sourceBucket?.InterviewRate is double sr)
        {
            score += Math.Clamp(sr * 0.1, 0, 5);
            factors.Add($"Source '{job.Source}' historical interview rate {sr}% (n={sourceBucket.Applications})");
        }

        if (match is not null && profile is not null)
        {
            if (profile.MinimumSalary is decimal minSal && job.SalaryMax is decimal max && max < minSal)
            {
                score -= 15;
                factors.Add("Salary below preference");
            }
            else if (job.WorkMode == profile.PreferredWorkMode)
            {
                score += 4;
                factors.Add("Work mode matches preference");
            }
        }

        var finalScore = Math.Clamp(Math.Round(score, 1), 0, 100);
        return new PriorityResult(finalScore, factors);
    }
}

public interface IDailyJobAgentService
{
    Task<DailyAgentRunDto> RunAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<DailyAgentRunDto>> ListRunsAsync(CancellationToken cancellationToken = default);
    Task<TodayDashboardDto> GetTodayAsync(CancellationToken cancellationToken = default);
}

public sealed record DailyAgentRunDto(
    Guid Id, DateTime StartedAt, DateTime? CompletedAt, DailyAgentRunStatus Status,
    int JobsDiscovered, int NewJobs, int QualifiedJobs, int HighPriorityJobs, int ActionsCreated, string? Summary);

public sealed record TodayDashboardDto(
    DailyAgentRunDto? LatestRun,
    IReadOnlyList<DailyActionItemDto> Actions,
    IReadOnlyList<PriorityJobDto> TopOpportunities,
    IReadOnlyList<AppNotificationDto> Notifications,
    string Summary,
    JobCatalogStatsDto? Catalog = null);

public sealed record DailyActionItemDto(
    Guid Id, DateOnly Date, DailyActionType Type, Guid? JobId, Guid? ApplicationId,
    int Priority, string Title, string Reason, DailyActionStatus Status, DateTime CreatedAt, DateTime? CompletedAt);

public sealed record PriorityJobDto(
    Guid JobId, string Title, string Company, double PriorityScore,
    IReadOnlyList<string> Factors, int? MatchScore = null, MatchDecision? Decision = null);
public sealed record AppNotificationDto(Guid Id, NotificationType Type, string Title, string Message, bool IsRead, DateTime CreatedAt, Guid? JobId, Guid? ApplicationId);

public interface IDailyActionService
{
    Task<IReadOnlyList<DailyActionItemDto>> ListAsync(DateOnly? date, CancellationToken cancellationToken = default);
    Task<DailyActionItemDto> CompleteAsync(Guid id, CancellationToken cancellationToken = default);
    Task<DailyActionItemDto> DismissAsync(Guid id, CancellationToken cancellationToken = default);
}

public interface INotificationService
{
    Task<IReadOnlyList<AppNotificationDto>> ListAsync(CancellationToken cancellationToken = default);
    Task MarkReadAsync(Guid id, CancellationToken cancellationToken = default);
}

public sealed class DailyActionService : IDailyActionService
{
    private readonly IAppDbContext _db;
    public DailyActionService(IAppDbContext db) => _db = db;

    public async Task<IReadOnlyList<DailyActionItemDto>> ListAsync(DateOnly? date, CancellationToken cancellationToken = default)
    {
        var d = date ?? DateOnly.FromDateTime(DateTime.UtcNow);
        return await _db.DailyActionItems.AsNoTracking()
            .Where(a => a.Date == d)
            .OrderByDescending(a => a.Priority)
            .Select(a => new DailyActionItemDto(a.Id, a.Date, a.Type, a.JobId, a.ApplicationId, a.Priority, a.Title, a.Reason, a.Status, a.CreatedAt, a.CompletedAt))
            .ToListAsync(cancellationToken);
    }

    public async Task<DailyActionItemDto> CompleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var item = await _db.DailyActionItems.FirstOrDefaultAsync(a => a.Id == id, cancellationToken)
            ?? throw new NotFoundException($"Action '{id}' was not found.");
        item.Status = DailyActionStatus.Completed;
        item.CompletedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);
        return new DailyActionItemDto(item.Id, item.Date, item.Type, item.JobId, item.ApplicationId, item.Priority, item.Title, item.Reason, item.Status, item.CreatedAt, item.CompletedAt);
    }

    public async Task<DailyActionItemDto> DismissAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var item = await _db.DailyActionItems.FirstOrDefaultAsync(a => a.Id == id, cancellationToken)
            ?? throw new NotFoundException($"Action '{id}' was not found.");
        item.Status = DailyActionStatus.Dismissed;
        item.CompletedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);
        return new DailyActionItemDto(item.Id, item.Date, item.Type, item.JobId, item.ApplicationId, item.Priority, item.Title, item.Reason, item.Status, item.CreatedAt, item.CompletedAt);
    }
}

public sealed class NotificationService : INotificationService
{
    private readonly IAppDbContext _db;
    public NotificationService(IAppDbContext db) => _db = db;

    public async Task<IReadOnlyList<AppNotificationDto>> ListAsync(CancellationToken cancellationToken = default) =>
        await _db.AppNotifications.AsNoTracking().OrderByDescending(n => n.CreatedAt).Take(100)
            .Select(n => new AppNotificationDto(n.Id, n.Type, n.Title, n.Message, n.IsRead, n.CreatedAt, n.JobId, n.ApplicationId))
            .ToListAsync(cancellationToken);

    public async Task MarkReadAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var n = await _db.AppNotifications.FirstOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new NotFoundException($"Notification '{id}' was not found.");
        n.IsRead = true;
        await _db.SaveChangesAsync(cancellationToken);
    }
}

public sealed class DailyJobAgentService : IDailyJobAgentService
{
    private readonly IAppDbContext _db;
    private readonly IJobDiscoveryService _discovery;
    private readonly IProfileDiscoveryRunner _profileRunner;
    private readonly IJobPriorityService _priority;
    private readonly IApplicationFollowUpService _followUps;
    private readonly IMatchingOptimizationService _optimization;
    private readonly IOptions<Phase5Options> _options;
    private readonly ILogger<DailyJobAgentService> _logger;
    private static readonly SemaphoreSlim Gate = new(1, 1);

    public DailyJobAgentService(
        IAppDbContext db,
        IJobDiscoveryService discovery,
        IProfileDiscoveryRunner profileRunner,
        IJobPriorityService priority,
        IApplicationFollowUpService followUps,
        IMatchingOptimizationService optimization,
        IOptions<Phase5Options> options,
        ILogger<DailyJobAgentService> logger)
    {
        _db = db;
        _discovery = discovery;
        _profileRunner = profileRunner;
        _priority = priority;
        _followUps = followUps;
        _optimization = optimization;
        _options = options;
        _logger = logger;
    }

    public async Task<DailyAgentRunDto> RunAsync(CancellationToken cancellationToken = default)
    {
        if (!await Gate.WaitAsync(0, cancellationToken))
        {
            throw new ConflictException("A daily agent run is already in progress.");
        }

        try
        {
            var run = new DailyJobAgentRun
            {
                Id = Guid.NewGuid(),
                StartedAt = DateTime.UtcNow,
                Status = DailyAgentRunStatus.Running
            };
            _db.DailyJobAgentRuns.Add(run);
            await _db.SaveChangesAsync(cancellationToken);

            var errors = new List<string>();
            var discovered = 0;
            var newJobs = 0;
            var qualified = 0;

            try
            {
                var general = await _discovery.DiscoverAsync(DiscoveryTrigger.Scheduled, cancellationToken);
                discovered += general.Found;
                newJobs += general.NewJobs;
                qualified += general.Apply + general.Review;
            }
            catch (Exception ex)
            {
                errors.Add($"General discovery: {ex.Message}");
                _logger.LogWarning(ex, "General discovery failed during daily agent");
            }

            try
            {
                var target = await _profileRunner.RunTargetCompaniesAsync(cancellationToken);
                discovered += target.Found;
                newJobs += target.NewJobs;
                qualified += target.Qualified;
            }
            catch (Exception ex)
            {
                errors.Add($"Target companies: {ex.Message}");
            }

            var profiles = await _db.JobSearchProfiles.Where(p => p.Enabled).ToListAsync(cancellationToken);
            foreach (var profile in profiles)
            {
                try
                {
                    var result = await _profileRunner.RunSearchProfileAsync(profile.Id, cancellationToken);
                    discovered += result.Found;
                    newJobs += result.NewJobs;
                    qualified += result.Qualified;
                }
                catch (Exception ex)
                {
                    errors.Add($"Profile {profile.Name}: {ex.Message}");
                }
            }

            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            var actions = 0;
            var highPriority = 0;
            var recentJobs = await _db.Jobs.AsNoTracking()
                .Where(j => j.DiscoveredAt >= DateTime.UtcNow.AddDays(-2) && j.AvailabilityStatus != JobAvailabilityStatus.Closed)
                .OrderByDescending(j => j.DiscoveredAt)
                .Take(100)
                .ToListAsync(cancellationToken);

            foreach (var job in recentJobs)
            {
                var p = await _priority.ScoreAsync(job.Id, cancellationToken);
                var entity = await _db.Jobs.FirstAsync(j => j.Id == job.Id, cancellationToken);
                entity.PriorityScore = p.Score;
                entity.PriorityReasonJson = JsonSerializer.Serialize(p.Factors);

                if (p.Score >= _options.Value.PriorityAlertThreshold)
                {
                    highPriority++;
                    actions += await EnsureActionAsync(today, DailyActionType.HighPriorityJob, job.Id, null,
                        (int)p.Score, $"{job.Title} @ {job.Company}", string.Join("; ", p.Factors), cancellationToken);
                    _db.AppNotifications.Add(new AppNotification
                    {
                        Id = Guid.NewGuid(),
                        Type = NotificationType.HighPriorityJob,
                        Title = "High priority job",
                        Message = $"{job.Title} at {job.Company} scored {p.Score}",
                        JobId = job.Id,
                        CreatedAt = DateTime.UtcNow
                    });
                }
            }

            var pendingReviews = await _db.ApplicationReviewItems.AsNoTracking()
                .Where(r => r.Status == ApplicationReviewStatus.Pending)
                .Take(50).ToListAsync(cancellationToken);
            foreach (var review in pendingReviews)
            {
                actions += await EnsureActionAsync(today, DailyActionType.ResolveQuestion, review.JobId, review.ApplicationId,
                    80, "Resolve application question", review.QuestionText, cancellationToken);
            }

            var ready = await _db.Applications.AsNoTracking()
                .Include(a => a.Job)
                .Where(a => a.Status == ApplicationStatus.ReadyForSubmit)
                .Take(50).ToListAsync(cancellationToken);
            foreach (var app in ready)
            {
                actions += await EnsureActionAsync(today, DailyActionType.ReadyForSubmit, app.JobId, app.Id,
                    85, $"Ready for submit: {app.Job.Title}", "Dry-run complete; manual approval required", cancellationToken);
            }

            var draftCvs = await _db.CvVersions.AsNoTracking()
                .Where(v => v.Status == DocumentVersionStatus.Draft || v.Status == DocumentVersionStatus.NeedsReview)
                .Take(50).ToListAsync(cancellationToken);
            foreach (var cv in draftCvs)
            {
                actions += await EnsureActionAsync(today, DailyActionType.ApproveCv, cv.JobId, null,
                    70, "Approve tailored CV", cv.Notes ?? cv.Status.ToString(), cancellationToken);
            }

            actions += await _followUps.GenerateFollowUpActionsAsync(today, cancellationToken);
            await _optimization.GenerateSuggestionsAsync(cancellationToken);

            run.JobsDiscovered = discovered;
            run.NewJobs = newJobs;
            run.QualifiedJobs = qualified;
            run.HighPriorityJobs = highPriority;
            run.ActionsCreated = actions;
            run.CompletedAt = DateTime.UtcNow;
            run.Status = errors.Count == 0 ? DailyAgentRunStatus.Succeeded : DailyAgentRunStatus.Partial;
            run.ErrorSummary = errors.Count == 0 ? null : string.Join(" | ", errors);
            run.Summary =
                $"Today: {discovered} jobs discovered, {newJobs} new, {qualified} qualified, {highPriority} high-priority, {actions} actions.";
            await _db.SaveChangesAsync(cancellationToken);
            return Map(run);
        }
        finally
        {
            Gate.Release();
        }
    }

    public async Task<IReadOnlyList<DailyAgentRunDto>> ListRunsAsync(CancellationToken cancellationToken = default) =>
        await _db.DailyJobAgentRuns.AsNoTracking().OrderByDescending(r => r.StartedAt).Take(30)
            .Select(r => new DailyAgentRunDto(r.Id, r.StartedAt, r.CompletedAt, r.Status, r.JobsDiscovered, r.NewJobs, r.QualifiedJobs, r.HighPriorityJobs, r.ActionsCreated, r.Summary))
            .ToListAsync(cancellationToken);

    public async Task<TodayDashboardDto> GetTodayAsync(CancellationToken cancellationToken = default)
    {
        var profile = await _db.CandidateProfiles.AsNoTracking().OrderBy(p => p.CreatedAt).FirstOrDefaultAsync(cancellationToken);
        var profileId = profile?.Id;

        var latest = await _db.DailyJobAgentRuns.AsNoTracking().OrderByDescending(r => r.StartedAt).FirstOrDefaultAsync(cancellationToken);
        var actions = await _db.DailyActionItems.AsNoTracking()
            .Where(a => a.Date == DateOnly.FromDateTime(DateTime.UtcNow) && a.Status == DailyActionStatus.Pending)
            .OrderByDescending(a => a.Priority).Take(50)
            .Select(a => new DailyActionItemDto(a.Id, a.Date, a.Type, a.JobId, a.ApplicationId, a.Priority, a.Title, a.Reason, a.Status, a.CreatedAt, a.CompletedAt))
            .ToListAsync(cancellationToken);

        JobCatalogStatsDto? catalog = null;
        List<PriorityJobDto> topDto = [];
        if (profileId is Guid pid)
        {
            var matches = _db.JobMatches.AsNoTracking().Where(m => m.CandidateProfileId == pid);
            var discovered = await _db.Jobs.CountAsync(cancellationToken);
            var relevant = await matches.CountAsync(m => m.Relevance == JobCandidateRelevance.Relevant, cancellationToken);
            var irrelevant = await matches.CountAsync(m => m.Relevance == JobCandidateRelevance.Irrelevant, cancellationToken);
            var apply = await matches.CountAsync(m => m.Relevance == JobCandidateRelevance.Relevant && m.Decision == MatchDecision.Apply, cancellationToken);
            var review = await matches.CountAsync(m => m.Relevance == JobCandidateRelevance.Relevant && m.Decision == MatchDecision.Review, cancellationToken);
            catalog = new JobCatalogStatsDto(discovered, relevant, irrelevant, apply, review);

            var top = await (
                from m in _db.JobMatches.AsNoTracking()
                join j in _db.Jobs.AsNoTracking() on m.JobId equals j.Id
                where m.CandidateProfileId == pid
                      && m.Relevance == JobCandidateRelevance.Relevant
                      && j.AvailabilityStatus != JobAvailabilityStatus.Closed
                orderby m.Score descending
                select new { j, m }).Take(20).ToListAsync(cancellationToken);

            topDto = top.Select(x => new PriorityJobDto(
                x.j.Id, x.j.Title, x.j.Company, x.j.PriorityScore ?? x.m.Score,
                string.IsNullOrWhiteSpace(x.j.PriorityReasonJson) ? [] : JsonSerializer.Deserialize<List<string>>(x.j.PriorityReasonJson) ?? [],
                x.m.Score, x.m.Decision)).ToList();
        }

        var notifications = await _db.AppNotifications.AsNoTracking().OrderByDescending(n => n.CreatedAt).Take(20)
            .Select(n => new AppNotificationDto(n.Id, n.Type, n.Title, n.Message, n.IsRead, n.CreatedAt, n.JobId, n.ApplicationId))
            .ToListAsync(cancellationToken);

        var summary = latest?.Summary ?? "No daily agent run yet.";
        if (catalog is not null)
            summary = $"{summary} Catalog: {catalog.Discovered} discovered, {catalog.Relevant} relevant, {catalog.Apply} apply, {catalog.Review} review.";

        return new TodayDashboardDto(latest is null ? null : Map(latest), actions, topDto, notifications, summary, catalog);
    }

    private async Task<int> EnsureActionAsync(
        DateOnly date, DailyActionType type, Guid? jobId, Guid? applicationId,
        int priority, string title, string reason, CancellationToken ct)
    {
        var exists = await _db.DailyActionItems.AnyAsync(a =>
            a.Date == date && a.Type == type && a.JobId == jobId && a.ApplicationId == applicationId
            && a.Status == DailyActionStatus.Pending, ct);
        if (exists) return 0;

        _db.DailyActionItems.Add(new DailyActionItem
        {
            Id = Guid.NewGuid(),
            Date = date,
            Type = type,
            JobId = jobId,
            ApplicationId = applicationId,
            Priority = priority,
            Title = title,
            Reason = Truncate(reason, 2000),
            Status = DailyActionStatus.Pending,
            CreatedAt = DateTime.UtcNow
        });
        return 1;
    }

    private static string Truncate(string value, int max) => value.Length <= max ? value : value[..max];
    private static DailyAgentRunDto Map(DailyJobAgentRun r) =>
        new(r.Id, r.StartedAt, r.CompletedAt, r.Status, r.JobsDiscovered, r.NewJobs, r.QualifiedJobs, r.HighPriorityJobs, r.ActionsCreated, r.Summary);
}

public interface IApplicationFollowUpService
{
    Task<int> GenerateFollowUpActionsAsync(DateOnly date, CancellationToken cancellationToken = default);
}

public sealed class ApplicationFollowUpService : IApplicationFollowUpService
{
    private readonly IAppDbContext _db;
    private readonly IOptions<Phase5Options> _options;

    public ApplicationFollowUpService(IAppDbContext db, IOptions<Phase5Options> options)
    {
        _db = db;
        _options = options;
    }

    public async Task<int> GenerateFollowUpActionsAsync(DateOnly date, CancellationToken cancellationToken = default)
    {
        var cutoff = DateTime.UtcNow.AddDays(-_options.Value.FollowUpDays);
        var apps = await _db.Applications.AsNoTracking().Include(a => a.Job)
            .Where(a => a.Status == ApplicationStatus.Applied && a.AppliedAt != null && a.AppliedAt < cutoff
                        && a.Outcome == ApplicationOutcome.Applied)
            .Take(50).ToListAsync(cancellationToken);

        var created = 0;
        foreach (var app in apps)
        {
            var exists = await _db.DailyActionItems.AnyAsync(a =>
                a.Date == date && a.Type == DailyActionType.FollowUp && a.ApplicationId == app.Id
                && a.Status == DailyActionStatus.Pending, cancellationToken);
            if (exists) continue;

            var days = (int)(DateTime.UtcNow - app.AppliedAt!.Value).TotalDays;
            _db.DailyActionItems.Add(new DailyActionItem
            {
                Id = Guid.NewGuid(),
                Date = date,
                Type = DailyActionType.FollowUp,
                JobId = app.JobId,
                ApplicationId = app.Id,
                Priority = 60,
                Title = $"Follow up: {app.Job.Title}",
                Reason = $"No response for {days} days (not treated as rejection).",
                Status = DailyActionStatus.Pending,
                CreatedAt = DateTime.UtcNow
            });
            created++;
        }

        if (created > 0) await _db.SaveChangesAsync(cancellationToken);
        return created;
    }
}

public interface IMatchingOptimizationService
{
    Task<IReadOnlyList<MatchingOptimizationSuggestionDto>> ListAsync(CancellationToken cancellationToken = default);
    Task GenerateSuggestionsAsync(CancellationToken cancellationToken = default);
    Task<MatchingConfigurationVersionDto> ApproveAsync(Guid suggestionId, CancellationToken cancellationToken = default);
    Task RejectAsync(Guid suggestionId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<MatchingConfigurationVersionDto>> ListConfigurationsAsync(CancellationToken cancellationToken = default);
    Task ActivateAsync(Guid configurationId, CancellationToken cancellationToken = default);
    Task<MatchingBacktestDto> BacktestAsync(Guid suggestionId, CancellationToken cancellationToken = default);
}

public sealed record MatchingOptimizationSuggestionDto(
    Guid Id, string ParameterName, string CurrentValue, string SuggestedValue, string Reason,
    int SampleSize, string ObservedMetricsJson, string? ExpectedEffect, double Confidence, MatchingSuggestionStatus Status, DateTime CreatedAt);

public sealed record MatchingConfigurationVersionDto(
    Guid Id, int Version, string ConfigurationJson, string Reason, DateTime CreatedAt, DateTime? ActivatedAt, string CreatedBy, bool IsActive);

public sealed record MatchingBacktestDto(
    string Label,
    int CurrentApplied,
    double? CurrentInterviewRate,
    double? CurrentOfferRate,
    int ProposedWouldQualify,
    double? ProposedHistoricalInterviewRate,
    double? ProposedHistoricalOfferRate,
    string Caution);

public sealed class MatchingOptimizationService : IMatchingOptimizationService
{
    private readonly IAppDbContext _db;
    private readonly IAnalyticsService _analytics;
    private readonly IOptions<MatchingOptions> _matching;
    private readonly IOptions<Phase5Options> _phase5;
    private readonly IMatchingConfigurationProvider? _configurationProvider;
    private readonly IRematchQueueService? _rematchQueue;
    private readonly IAuditService? _audit;

    public MatchingOptimizationService(
        IAppDbContext db,
        IAnalyticsService analytics,
        IOptions<MatchingOptions> matching,
        IOptions<Phase5Options> phase5)
    {
        _db = db;
        _analytics = analytics;
        _matching = matching;
        _phase5 = phase5;
    }
    public MatchingOptimizationService(
        IAppDbContext db, IAnalyticsService analytics, IOptions<MatchingOptions> matching, IOptions<Phase5Options> phase5,
        IMatchingConfigurationProvider configurationProvider, IRematchQueueService rematchQueue, IAuditService audit)
        : this(db, analytics, matching, phase5)
    {
        _configurationProvider = configurationProvider;
        _rematchQueue = rematchQueue;
        _audit = audit;
    }

    public async Task<IReadOnlyList<MatchingOptimizationSuggestionDto>> ListAsync(CancellationToken cancellationToken = default) =>
        await _db.MatchingOptimizationSuggestions.AsNoTracking().OrderByDescending(s => s.CreatedAt)
            .Select(s => new MatchingOptimizationSuggestionDto(s.Id, s.ParameterName, s.CurrentValue, s.SuggestedValue, s.Reason,
                s.SampleSize, s.ObservedMetricsJson, s.ExpectedEffect, s.Confidence, s.Status, s.CreatedAt))
            .ToListAsync(cancellationToken);

    public async Task GenerateSuggestionsAsync(CancellationToken cancellationToken = default)
    {
        var scores = await _analytics.GetScoresAsync(cancellationToken);
        var min = _phase5.Value.AnalyticsMinimumSampleSize;
        var high = scores.FirstOrDefault(s => s.Key == "90–100" && s.Applications >= min);
        var mid = scores.FirstOrDefault(s => s.Key == "80–89" && s.Applications >= min);
        if (high?.InterviewRate is double hr && mid?.InterviewRate is double mr && hr > mr + 5)
        {
            var existing = await _db.MatchingOptimizationSuggestions.AnyAsync(s =>
                s.ParameterName == "ApplyThreshold" && s.Status == MatchingSuggestionStatus.Proposed, cancellationToken);
            if (!existing)
            {
                var current = _matching.Value.ApplyThreshold;
                var suggested = Math.Min(95, current + 3);
                _db.MatchingOptimizationSuggestions.Add(new MatchingOptimizationSuggestion
                {
                    Id = Guid.NewGuid(),
                    ParameterName = "ApplyThreshold",
                    CurrentValue = current.ToString(),
                    SuggestedValue = suggested.ToString(),
                    Reason = $"Score bucket 90–100 has higher observed interview rate ({hr}%) than 80–89 ({mr}%).",
                    SampleSize = high.Applications + mid.Applications,
                    ObservedMetricsJson = JsonSerializer.Serialize(new
                    {
                        HighInterviewRate = high.InterviewRate,
                        MidInterviewRate = mid.InterviewRate,
                        HighApplications = high.Applications,
                        MidApplications = mid.Applications
                    }),
                    ExpectedEffect = "Fewer low-signal Apply decisions; potentially higher interview rate among applied jobs.",
                    Confidence = Math.Clamp((high.Applications + mid.Applications) / 40.0, 0.2, 0.85),
                    Status = MatchingSuggestionStatus.Proposed,
                    CreatedAt = DateTime.UtcNow
                });
                await _db.SaveChangesAsync(cancellationToken);
            }
        }
    }

    public async Task<MatchingConfigurationVersionDto> ApproveAsync(Guid suggestionId, CancellationToken cancellationToken = default)
    {
        var suggestion = await _db.MatchingOptimizationSuggestions.FirstOrDefaultAsync(s => s.Id == suggestionId, cancellationToken)
            ?? throw new NotFoundException($"Suggestion '{suggestionId}' was not found.");
        if (suggestion.Status != MatchingSuggestionStatus.Proposed)
        {
            throw new ValidationAppException("Only proposed suggestions can be approved.");
        }

        suggestion.Status = MatchingSuggestionStatus.Approved;
        suggestion.ReviewedAt = DateTime.UtcNow;

        var current = _matching.Value;
        var config = new Dictionary<string, object>
        {
            ["ApplyThreshold"] = current.ApplyThreshold,
            ["ReviewThreshold"] = current.ReviewThreshold,
            ["DeterministicWeight"] = current.DeterministicWeight,
            ["AiWeight"] = current.AiWeight,
            ["CoreSkillsWeight"] = current.CoreSkillsWeight,
            ["ExperienceWeight"] = current.ExperienceWeight,
            ["TitleWeight"] = current.TitleWeight,
            ["AdditionalSkillsWeight"] = current.AdditionalSkillsWeight
        };
        if (suggestion.ParameterName == "ApplyThreshold" && int.TryParse(suggestion.SuggestedValue, out var thr))
        {
            config["ApplyThreshold"] = thr;
        }

        var version = (await _db.MatchingConfigurationVersions.MaxAsync(v => (int?)v.Version, cancellationToken) ?? 0) + 1;
        foreach (var active in await _db.MatchingConfigurationVersions.Where(v => v.IsActive).ToListAsync(cancellationToken))
        {
            active.IsActive = false;
        }

        var entity = new MatchingConfigurationVersion
        {
            Id = Guid.NewGuid(),
            Version = version,
            ConfigurationJson = JsonSerializer.Serialize(config),
            Reason = suggestion.Reason,
            CreatedAt = DateTime.UtcNow,
            ActivatedAt = DateTime.UtcNow,
            CreatedBy = "Human",
            IsActive = true
        };
        _db.MatchingConfigurationVersions.Add(entity);
        suggestion.Status = MatchingSuggestionStatus.Applied;
        await _db.SaveChangesAsync(cancellationToken);
        _configurationProvider?.Invalidate();
        if (_rematchQueue is not null) await _rematchQueue.EnqueueAllOpenAsync("Matching configuration approved.", cancellationToken);
        if (_audit is not null) await _audit.RecordAsync(AuditEventType.MatchingConfigActivate, "Matching configuration approved.", "MatchingConfigurationVersion", entity.Id.ToString(), cancellationToken: cancellationToken);
        return Map(entity);
    }

    public async Task RejectAsync(Guid suggestionId, CancellationToken cancellationToken = default)
    {
        var suggestion = await _db.MatchingOptimizationSuggestions.FirstOrDefaultAsync(s => s.Id == suggestionId, cancellationToken)
            ?? throw new NotFoundException($"Suggestion '{suggestionId}' was not found.");
        suggestion.Status = MatchingSuggestionStatus.Rejected;
        suggestion.ReviewedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<MatchingConfigurationVersionDto>> ListConfigurationsAsync(CancellationToken cancellationToken = default) =>
        await _db.MatchingConfigurationVersions.AsNoTracking().OrderByDescending(v => v.Version)
            .Select(v => new MatchingConfigurationVersionDto(v.Id, v.Version, v.ConfigurationJson, v.Reason, v.CreatedAt, v.ActivatedAt, v.CreatedBy, v.IsActive))
            .ToListAsync(cancellationToken);

    public async Task ActivateAsync(Guid configurationId, CancellationToken cancellationToken = default)
    {
        var target = await _db.MatchingConfigurationVersions.FirstOrDefaultAsync(v => v.Id == configurationId, cancellationToken)
            ?? throw new NotFoundException($"Configuration '{configurationId}' was not found.");
        foreach (var v in await _db.MatchingConfigurationVersions.Where(x => x.IsActive).ToListAsync(cancellationToken))
        {
            v.IsActive = false;
        }

        target.IsActive = true;
        target.ActivatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);
        _configurationProvider?.Invalidate();
        if (_rematchQueue is not null) await _rematchQueue.EnqueueAllOpenAsync("Matching configuration activated.", cancellationToken);
        if (_audit is not null) await _audit.RecordAsync(AuditEventType.MatchingConfigActivate, "Matching configuration activated.", "MatchingConfigurationVersion", target.Id.ToString(), cancellationToken: cancellationToken);
    }

    public async Task<MatchingBacktestDto> BacktestAsync(Guid suggestionId, CancellationToken cancellationToken = default)
    {
        var suggestion = await _db.MatchingOptimizationSuggestions.AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == suggestionId, cancellationToken)
            ?? throw new NotFoundException($"Suggestion '{suggestionId}' was not found.");

        var applied = await _db.Applications.AsNoTracking()
            .Where(a => a.Status == ApplicationStatus.Applied || a.Outcome >= ApplicationOutcome.Applied)
            .Select(a => a.Id).CountAsync(cancellationToken);
        var interviews = await _db.Applications.CountAsync(a =>
            a.Outcome == ApplicationOutcome.Interview || a.Outcome == ApplicationOutcome.TechnicalInterview
            || a.Outcome == ApplicationOutcome.FinalInterview || a.Outcome == ApplicationOutcome.Offer
            || a.Outcome == ApplicationOutcome.Accepted || a.Outcome == ApplicationOutcome.Declined, cancellationToken);
        var offers = await _db.Applications.CountAsync(a =>
            a.Outcome == ApplicationOutcome.Offer || a.Outcome == ApplicationOutcome.Accepted || a.Outcome == ApplicationOutcome.Declined, cancellationToken);

        var threshold = int.TryParse(suggestion.SuggestedValue, out var t) ? t : _matching.Value.ApplyThreshold;
        var would = await (
            from m in _db.JobMatches.AsNoTracking()
            where m.Score >= threshold && !m.IsBlocked
            select m.JobId).Distinct().CountAsync(cancellationToken);

        return new MatchingBacktestDto(
            "Retrospective simulation",
            applied,
            applied == 0 ? null : Math.Round(100.0 * interviews / applied, 1),
            applied == 0 ? null : Math.Round(100.0 * offers / applied, 1),
            would,
            applied == 0 ? null : Math.Round(100.0 * interviews / applied, 1),
            applied == 0 ? null : Math.Round(100.0 * offers / applied, 1),
            "Retrospective simulation only — not proof of future performance.");
    }

    private static MatchingConfigurationVersionDto Map(MatchingConfigurationVersion v) =>
        new(v.Id, v.Version, v.ConfigurationJson, v.Reason, v.CreatedAt, v.ActivatedAt, v.CreatedBy, v.IsActive);
}
