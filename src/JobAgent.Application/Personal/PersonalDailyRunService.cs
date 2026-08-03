using System.Text.RegularExpressions;
using JobAgent.Application.Automation;
using JobAgent.Application.Common;
using JobAgent.Application.DTOs;
using JobAgent.Application.Interfaces;
using JobAgent.Application.JobSources;
using JobAgent.Application.Options;
using JobAgent.Application.Phase5;
using JobAgent.Application.Services;
using JobAgent.Domain.Entities;
using JobAgent.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace JobAgent.Application.Personal;

public interface IPersonalDailyRunService
{
    Task<PersonalDailyRunDto> RunAsync(CancellationToken cancellationToken = default);
    Task<PersonalTodayDashboardDto> GetTodayAsync(CancellationToken cancellationToken = default);
}

public sealed record PersonalReadinessItemDto(string Key, string Label, bool Ready, string? Detail);

public sealed record PersonalTodayJobDto(
    Guid JobId,
    string Title,
    string Company,
    string Source,
    int Score,
    MatchDecision Decision,
    string DryRunStatus,
    Guid? ApplicationId,
    bool CanSubmit,
    string? ApplicationUrl);

public sealed record PersonalDailyRunDto(
    Guid Id,
    DateTime StartedAt,
    DateTime? CompletedAt,
    DailyAgentRunStatus Status,
    int JobsDiscovered,
    int NewJobs,
    int QualifiedJobs,
    int DryRunsAttempted,
    int DryRunsReady,
    int ActionsCreated,
    string? Summary);

public sealed record PersonalTodayDashboardDto(
    PersonalDailyRunDto? LatestRun,
    IReadOnlyList<PersonalReadinessItemDto> Readiness,
    bool IsReadyToApply,
    IReadOnlyList<PersonalTodayJobDto> TopJobs,
    IReadOnlyList<DailyActionItemDto> Actions,
    JobCatalogStatsDto? Catalog,
    string Summary);

public sealed class PersonalDailyRunService : IPersonalDailyRunService
{
    public const string RunSummaryPrefix = "[Personal]";

    private static readonly string[] PersonalSources = ["Jobicy", "Arbeitsagentur"];
    private static readonly SemaphoreSlim Gate = new(1, 1);

    private readonly IAppDbContext _db;
    private readonly IJobDiscoveryService _discovery;
    private readonly IJobApplicationService _applications;
    private readonly IOptions<PersonalModeOptions> _options;
    private readonly IOptions<ApplicationAutomationOptions> _automation;
    private readonly ILogger<PersonalDailyRunService> _logger;

    public PersonalDailyRunService(
        IAppDbContext db,
        IJobDiscoveryService discovery,
        IJobApplicationService applications,
        IOptions<PersonalModeOptions> options,
        IOptions<ApplicationAutomationOptions> automation,
        ILogger<PersonalDailyRunService> logger)
    {
        _db = db;
        _discovery = discovery;
        _applications = applications;
        _options = options;
        _automation = automation;
        _logger = logger;
    }

    public async Task<PersonalDailyRunDto> RunAsync(CancellationToken cancellationToken = default)
    {
        if (!await Gate.WaitAsync(0, cancellationToken))
        {
            throw new ConflictException("A personal daily run is already in progress.");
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
                var summary = await _discovery.DiscoverAsync(DiscoveryTrigger.Scheduled, cancellationToken);
                discovered = summary.Found;
                newJobs = summary.NewJobs;
                qualified = summary.Apply + summary.Review;
            }
            catch (Exception ex)
            {
                errors.Add($"Discovery: {ex.Message}");
                _logger.LogWarning(ex, "Personal daily discovery failed");
            }

            var profile = await _db.CandidateProfiles.AsNoTracking()
                .OrderBy(p => p.CreatedAt)
                .FirstOrDefaultAsync(cancellationToken);

            var topJobs = profile is null
                ? []
                : await SelectTopJobsAsync(profile.Id, cancellationToken);

            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            var actions = 0;
            var dryRunsAttempted = 0;
            var dryRunsReady = 0;
            var dryRunBudget = Math.Max(0, _options.Value.DryRunBudgetPerDay);
            var automationEnabled = _automation.Value.Enabled;

            foreach (var entry in topJobs)
            {
                actions += await EnsureActionAsync(
                    today,
                    DailyActionType.ReviewJob,
                    entry.Job.Id,
                    null,
                    entry.Match.Score,
                    $"{entry.Job.Title} @ {entry.Job.Company}",
                    $"Score {entry.Match.Score} · {entry.Job.Source}",
                    cancellationToken);
            }

            foreach (var entry in topJobs)
            {
                if (dryRunBudget <= 0)
                {
                    break;
                }

                if (!automationEnabled)
                {
                    break;
                }

                if (string.IsNullOrWhiteSpace(entry.Job.ApplicationUrl))
                {
                    continue;
                }

                if (entry.Match.IsBlocked && !entry.Match.IsManualOverride)
                {
                    continue;
                }

                try
                {
                    var prepared = await _applications.PrepareAsync(entry.Job.Id, cancellationToken);
                    dryRunsAttempted++;
                    dryRunBudget--;

                    var result = await _applications.RunAsync(prepared.Id, dryRun: true, cancellationToken);
                    if (result.Outcome == ApplicationAutomationOutcome.ReadyForSubmit)
                    {
                        dryRunsReady++;
                        actions += await EnsureActionAsync(
                            today,
                            DailyActionType.ReadyForSubmit,
                            entry.Job.Id,
                            prepared.Id,
                            entry.Match.Score,
                            $"Ready for review: {entry.Job.Title}",
                            "Dry-run completed; manual submit required",
                            cancellationToken);
                    }
                    else if (result.Outcome is ApplicationAutomationOutcome.NeedsReview
                        or ApplicationAutomationOutcome.NeedsManualAction)
                    {
                        actions += await EnsureActionAsync(
                            today,
                            DailyActionType.ReviewJob,
                            entry.Job.Id,
                            prepared.Id,
                            entry.Match.Score,
                            $"Manual apply: {entry.Job.Title}",
                            result.FailureMessage ?? "Open the job link and apply manually",
                            cancellationToken);
                    }
                }
                catch (Exception ex)
                {
                    errors.Add($"{entry.Job.Title}: {ex.Message}");
                    _logger.LogWarning(ex, "Personal dry-run failed for job {JobId}", entry.Job.Id);
                }
            }

            run.JobsDiscovered = discovered;
            run.NewJobs = newJobs;
            run.QualifiedJobs = qualified;
            run.HighPriorityJobs = dryRunsReady;
            run.ActionsCreated = actions;
            run.CompletedAt = DateTime.UtcNow;
            run.Status = errors.Count == 0 ? DailyAgentRunStatus.Succeeded : DailyAgentRunStatus.Partial;
            run.ErrorSummary = errors.Count == 0 ? null : Truncate(string.Join(" | ", errors), 4000);
            run.Summary =
                $"{RunSummaryPrefix} {discovered} discovered, {newJobs} new, {qualified} qualified, {topJobs.Count} top jobs, {dryRunsAttempted} dry-runs ({dryRunsReady} ready), {actions} actions.";
            await _db.SaveChangesAsync(cancellationToken);
            return MapRun(run, dryRunsAttempted, dryRunsReady);
        }
        finally
        {
            Gate.Release();
        }
    }

    public async Task<PersonalTodayDashboardDto> GetTodayAsync(CancellationToken cancellationToken = default)
    {
        var readiness = await BuildReadinessAsync(cancellationToken);
        var isReady = readiness.All(r => r.Ready);

        var profile = await _db.CandidateProfiles.AsNoTracking()
            .OrderBy(p => p.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

        var latest = await _db.DailyJobAgentRuns.AsNoTracking()
            .Where(r => r.Summary != null && r.Summary.StartsWith(RunSummaryPrefix))
            .OrderByDescending(r => r.StartedAt)
            .FirstOrDefaultAsync(cancellationToken);

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var actions = await _db.DailyActionItems.AsNoTracking()
            .Where(a => a.Date == today && a.Status == DailyActionStatus.Pending)
            .OrderByDescending(a => a.Priority)
            .Take(50)
            .Select(a => new DailyActionItemDto(
                a.Id, a.Date, a.Type, a.JobId, a.ApplicationId, a.Priority, a.Title, a.Reason, a.Status, a.CreatedAt, a.CompletedAt))
            .ToListAsync(cancellationToken);

        JobCatalogStatsDto? catalog = null;
        IReadOnlyList<PersonalTodayJobDto> topJobs = [];
        if (profile is not null)
        {
            var discovered = await _db.Jobs.AsNoTracking().CountAsync(cancellationToken);
            var relevant = await _db.JobMatches.AsNoTracking()
                .CountAsync(m => m.CandidateProfileId == profile.Id && m.Relevance == JobCandidateRelevance.Relevant, cancellationToken);
            var irrelevant = await _db.JobMatches.AsNoTracking()
                .CountAsync(m => m.CandidateProfileId == profile.Id && m.Relevance == JobCandidateRelevance.Irrelevant, cancellationToken);
            var apply = await _db.JobMatches.AsNoTracking()
                .CountAsync(m => m.CandidateProfileId == profile.Id && m.Decision == MatchDecision.Apply, cancellationToken);
            var review = await _db.JobMatches.AsNoTracking()
                .CountAsync(m => m.CandidateProfileId == profile.Id && m.Decision == MatchDecision.Review, cancellationToken);
            catalog = new JobCatalogStatsDto(discovered, relevant, irrelevant, apply, review);

            topJobs = await BuildTopJobDtosAsync(profile.Id, cancellationToken);
        }

        var summary = latest?.Summary ?? "No personal daily run yet. Press Run daily or wait for the morning cron.";
        if (catalog is not null)
        {
            summary = $"{summary} Catalog: {catalog.Discovered} jobs, {catalog.Relevant} relevant, {catalog.Apply} apply, {catalog.Review} review.";
        }

        return new PersonalTodayDashboardDto(
            latest is null ? null : MapRunFromEntity(latest),
            readiness,
            isReady,
            topJobs,
            actions,
            catalog,
            summary);
    }

    internal async Task<IReadOnlyList<(Job Job, JobMatch Match)>> SelectTopJobsAsync(
        Guid profileId,
        CancellationToken cancellationToken)
    {
        var minScore = _options.Value.MinFinalScore;
        var take = Math.Max(1, _options.Value.TopJobsCount);

        var rows = await (
            from m in _db.JobMatches.AsNoTracking()
            join j in _db.Jobs.AsNoTracking() on m.JobId equals j.Id
            where m.CandidateProfileId == profileId
                  && m.Relevance == JobCandidateRelevance.Relevant
                  && (m.Decision == MatchDecision.Review || m.Decision == MatchDecision.Apply)
                  && m.Score >= minScore
                  && PersonalSources.Contains(j.Source)
                  && j.AvailabilityStatus != JobAvailabilityStatus.Closed
            orderby m.Score descending, j.DiscoveredAt descending
            select new { Job = j, Match = m })
            .Take(take)
            .ToListAsync(cancellationToken);

        return rows.Select(r => (r.Job, r.Match)).ToList();
    }

    private async Task<IReadOnlyList<PersonalTodayJobDto>> BuildTopJobDtosAsync(
        Guid profileId,
        CancellationToken cancellationToken)
    {
        var entries = await SelectTopJobsAsync(profileId, cancellationToken);
        var jobIds = entries.Select(e => e.Job.Id).ToList();
        var apps = await _db.Applications.AsNoTracking()
            .Where(a => a.CandidateProfileId == profileId && jobIds.Contains(a.JobId))
            .ToDictionaryAsync(a => a.JobId, cancellationToken);

        var automationEnabled = _automation.Value.Enabled;
        var result = new List<PersonalTodayJobDto>();
        foreach (var (job, match) in entries)
        {
            apps.TryGetValue(job.Id, out var app);
            var dryRunStatus = ResolveDryRunStatus(job, app, automationEnabled);
            var canSubmit = app?.Status == ApplicationStatus.ReadyForSubmit;
            result.Add(new PersonalTodayJobDto(
                job.Id,
                job.Title,
                job.Company,
                job.Source,
                match.Score,
                match.Decision,
                dryRunStatus,
                app?.Id,
                canSubmit,
                job.ApplicationUrl));
        }

        return result;
    }

    internal static string ResolveDryRunStatus(Job job, Domain.Entities.Application? app, bool automationEnabled)
    {
        if (!automationEnabled)
        {
            return "NotAutomatable";
        }

        if (string.IsNullOrWhiteSpace(job.ApplicationUrl))
        {
            return "NotAutomatable";
        }

        if (app is null)
        {
            return "NotStarted";
        }

        return app.Status switch
        {
            ApplicationStatus.ReadyForSubmit => "ReadyForSubmit",
            ApplicationStatus.NeedsReview => "NeedsReview",
            ApplicationStatus.Failed => "Failed",
            ApplicationStatus.Applying => "NeedsReview",
            ApplicationStatus.Qualified => "NotStarted",
            ApplicationStatus.Analyzed => "NotStarted",
            ApplicationStatus.Discovered => "NotStarted",
            _ => "NotStarted"
        };
    }

    private async Task<IReadOnlyList<PersonalReadinessItemDto>> BuildReadinessAsync(CancellationToken cancellationToken)
    {
        var profile = await _db.CandidateProfiles.AsNoTracking()
            .Include(p => p.CVs)
            .OrderBy(p => p.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

        var hasPrimaryCv = profile?.CVs.Any(c => c.IsPrimary) == true;
        var enabledProfiles = await _db.JobSearchProfiles.AsNoTracking().CountAsync(p => p.Enabled, cancellationToken);
        var hasLocations = profile?.PreferredLocations.Count > 0;
        var skillCount = profile is null
            ? 0
            : await _db.CandidateSkills.AsNoTracking().CountAsync(s => s.CandidateProfileId == profile.Id, cancellationToken);

        return
        [
            new("primary-cv", "Primary CV uploaded", hasPrimaryCv, hasPrimaryCv ? null : "Upload and set a primary CV"),
            new("search-profile", "Enabled search profile", enabledProfiles > 0, enabledProfiles > 0 ? null : "Create and enable a search profile"),
            new("locations", "Profile locations configured", hasLocations == true, hasLocations == true ? null : "Add Germany, Remote, or target cities"),
            new("skills", "Skills configured", skillCount > 0, skillCount > 0 ? null : "Add core skills in Skills page"),
            new("automation", "Dry-run automation enabled", _automation.Value.Enabled,
                _automation.Value.Enabled ? null : "Set ApplicationAutomation:Enabled=true"),
        ];
    }

    private async Task<int> EnsureActionAsync(
        DateOnly date,
        DailyActionType type,
        Guid? jobId,
        Guid? applicationId,
        int priority,
        string title,
        string reason,
        CancellationToken cancellationToken)
    {
        var exists = await _db.DailyActionItems.AnyAsync(a =>
            a.Date == date && a.Type == type && a.JobId == jobId && a.ApplicationId == applicationId
            && a.Status == DailyActionStatus.Pending, cancellationToken);
        if (exists)
        {
            return 0;
        }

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

    private static PersonalDailyRunDto MapRun(DailyJobAgentRun run, int dryRunsAttempted, int dryRunsReady) =>
        new(run.Id, run.StartedAt, run.CompletedAt, run.Status, run.JobsDiscovered, run.NewJobs, run.QualifiedJobs,
            dryRunsAttempted, dryRunsReady, run.ActionsCreated, run.Summary);

    private static PersonalDailyRunDto MapRunFromEntity(DailyJobAgentRun run)
    {
        var (attempted, ready) = ParseDryRunCounts(run.Summary);
        return MapRun(run, attempted, ready);
    }

    private static (int Attempted, int Ready) ParseDryRunCounts(string? summary)
    {
        if (string.IsNullOrWhiteSpace(summary))
        {
            return (0, 0);
        }

        var match = Regex.Match(summary, @"(\d+) dry-runs \((\d+) ready\)");
        if (!match.Success)
        {
            return (0, 0);
        }

        return (int.Parse(match.Groups[1].Value), int.Parse(match.Groups[2].Value));
    }

    private static string Truncate(string value, int max) => value.Length <= max ? value : value[..max];
}
