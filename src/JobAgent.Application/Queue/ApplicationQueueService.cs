using JobAgent.Application.Automation;
using JobAgent.Application.Common;
using JobAgent.Application.Documents;
using JobAgent.Application.DTOs;
using JobAgent.Application.Interfaces;
using JobAgent.Application.Options;
using JobAgent.Domain.Entities;
using JobAgent.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace JobAgent.Application.Queue;

public interface IApplicationQueueService
{
    Task<ApplicationQueueItemDto> EnqueueAsync(Guid applicationId, int? manualPriority, CancellationToken cancellationToken = default);
    Task RemoveAsync(Guid applicationId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ApplicationQueueItemDto>> ListAsync(CancellationToken cancellationToken = default);
    Task<ApplicationQueueItemDto> RetryAsync(Guid queueItemId, CancellationToken cancellationToken = default);
    Task<ApplicationQueueItemDto> UpdatePriorityAsync(Guid queueItemId, int priority, CancellationToken cancellationToken = default);
    Task ProcessNextAsync(CancellationToken cancellationToken = default);
}

public sealed record ApplicationQueueItemDto(
    Guid Id,
    Guid ApplicationId,
    int Priority,
    double PriorityScore,
    string? PriorityReason,
    ApplicationQueueStatus Status,
    DateTime QueuedAt,
    DateTime? StartedAt,
    DateTime? CompletedAt,
    int AttemptCount,
    DateTime? NextAttemptAt,
    string? LastError,
    string? JobTitle,
    string? Company,
    int? MatchScore,
    string? Provider,
    string? CvFileName);

public sealed class ApplicationQueueService : IApplicationQueueService
{
    private readonly IAppDbContext _db;
    private readonly IJobApplicationService _applications;
    private readonly IDocumentSelectionService _documents;
    private readonly IOptions<ApplicationQueueOptions> _queueOptions;
    private readonly IOptions<ApplicationAutomationOptions> _automation;
    private readonly ILogger<ApplicationQueueService> _logger;

    public ApplicationQueueService(
        IAppDbContext db,
        IJobApplicationService applications,
        IDocumentSelectionService documents,
        IOptions<ApplicationQueueOptions> queueOptions,
        IOptions<ApplicationAutomationOptions> automation,
        ILogger<ApplicationQueueService> logger)
    {
        _db = db;
        _applications = applications;
        _documents = documents;
        _queueOptions = queueOptions;
        _automation = automation;
        _logger = logger;
    }

    public async Task<ApplicationQueueItemDto> EnqueueAsync(
        Guid applicationId,
        int? manualPriority,
        CancellationToken cancellationToken = default)
    {
        if (!_queueOptions.Value.Enabled)
        {
            throw new ValidationAppException("Application queue is disabled.");
        }

        if (!_automation.Value.Enabled)
        {
            throw new ValidationAppException("ApplicationAutomation must be enabled to queue applications.");
        }

        var app = await _db.Applications
            .Include(a => a.Job)
            .Include(a => a.CandidateProfile).ThenInclude(p => p.CVs)
            .FirstOrDefaultAsync(a => a.Id == applicationId, cancellationToken)
            ?? throw new NotFoundException($"Application '{applicationId}' was not found.");

        if (app.Status == ApplicationStatus.Applied || app.Outcome == ApplicationOutcome.Applied)
        {
            throw new ConflictException("Application already submitted.");
        }

        var existing = await _db.ApplicationQueueItems
            .FirstOrDefaultAsync(q => q.ApplicationId == applicationId
                && q.Status != ApplicationQueueStatus.Cancelled
                && q.Status != ApplicationQueueStatus.Completed, cancellationToken);
        if (existing is not null)
        {
            throw new ConflictException("Application is already queued.");
        }

        var match = await _db.JobMatches.AsNoTracking()
            .FirstOrDefaultAsync(m => m.JobId == app.JobId && m.CandidateProfileId == app.CandidateProfileId, cancellationToken);
        if (match is { IsBlocked: true } && !match.IsManualOverride)
        {
            throw new ValidationAppException($"Hard blocker prevents queueing: {match.BlockReason}");
        }

        var pendingReviews = await _db.ApplicationReviewItems
            .CountAsync(r => r.ApplicationId == applicationId && r.Status == ApplicationReviewStatus.Pending, cancellationToken);
        if (pendingReviews > 0)
        {
            throw new ValidationAppException("Resolve pending review items before queueing.");
        }

        var selection = await _documents.ResolveForApplicationAsync(applicationId, cancellationToken);
        if (selection.CvVersionId is Guid cvVersionId)
        {
            var approved = await _db.CvVersions.AnyAsync(
                v => v.Id == cvVersionId && v.Status == DocumentVersionStatus.Approved, cancellationToken);
            if (!approved && selection.SelectionReason.Contains("tailored", StringComparison.OrdinalIgnoreCase))
            {
                throw new ValidationAppException("Selected tailored CV must be approved.");
            }

            app.SelectedCvVersionId = selection.CvVersionId;
        }

        if (selection.SourceCvId is Guid sourceCv)
        {
            app.SelectedCvId = sourceCv;
        }

        app.SelectedCoverLetterId = selection.CoverLetterId;
        app.RoleCategory = RoleCategoryNormalizer.Categorize(app.Job.Title);

        var score = match?.Score ?? 0;
        var priorityScore = manualPriority ?? score;
        var reason = manualPriority is null
            ? $"Match score {score}; role {app.RoleCategory}"
            : $"Manual priority {manualPriority}";

        var item = new ApplicationQueueItem
        {
            Id = Guid.NewGuid(),
            ApplicationId = applicationId,
            Priority = priorityScore,
            PriorityScore = priorityScore,
            PriorityReason = reason,
            Status = ApplicationQueueStatus.Pending,
            QueuedAt = DateTime.UtcNow,
            AttemptCount = 0
        };
        _db.ApplicationQueueItems.Add(item);
        _db.ApplicationEvents.Add(new ApplicationEvent
        {
            Id = Guid.NewGuid(),
            ApplicationId = applicationId,
            EventType = ApplicationEventType.Queued,
            OccurredAt = DateTime.UtcNow,
            Source = "System",
            Notes = reason,
            CreatedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync(cancellationToken);
        _logger.LogInformation("ApplicationQueued ApplicationId={ApplicationId} QueueItemId={QueueItemId}", applicationId, item.Id);
        return await MapAsync(item, cancellationToken);
    }

    public async Task RemoveAsync(Guid applicationId, CancellationToken cancellationToken = default)
    {
        var items = await _db.ApplicationQueueItems
            .Where(q => q.ApplicationId == applicationId
                        && q.Status != ApplicationQueueStatus.Completed
                        && q.Status != ApplicationQueueStatus.Cancelled)
            .ToListAsync(cancellationToken);
        foreach (var item in items)
        {
            item.Status = ApplicationQueueStatus.Cancelled;
            item.CompletedAt = DateTime.UtcNow;
        }

        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ApplicationQueueItemDto>> ListAsync(CancellationToken cancellationToken = default)
    {
        var items = await _db.ApplicationQueueItems.AsNoTracking()
            .OrderByDescending(q => q.PriorityScore)
            .ThenBy(q => q.QueuedAt)
            .Take(100)
            .ToListAsync(cancellationToken);
        var result = new List<ApplicationQueueItemDto>();
        foreach (var item in items)
        {
            result.Add(await MapAsync(item, cancellationToken));
        }

        return result;
    }

    public async Task<ApplicationQueueItemDto> RetryAsync(Guid queueItemId, CancellationToken cancellationToken = default)
    {
        var item = await _db.ApplicationQueueItems.FirstOrDefaultAsync(q => q.Id == queueItemId, cancellationToken)
            ?? throw new NotFoundException($"Queue item '{queueItemId}' was not found.");
        item.Status = ApplicationQueueStatus.Pending;
        item.NextAttemptAt = DateTime.UtcNow;
        item.LastError = null;
        await _db.SaveChangesAsync(cancellationToken);
        return await MapAsync(item, cancellationToken);
    }

    public async Task<ApplicationQueueItemDto> UpdatePriorityAsync(Guid queueItemId, int priority, CancellationToken cancellationToken = default)
    {
        var item = await _db.ApplicationQueueItems.FirstOrDefaultAsync(q => q.Id == queueItemId, cancellationToken)
            ?? throw new NotFoundException($"Queue item '{queueItemId}' was not found.");
        item.Priority = priority;
        item.PriorityScore = priority;
        item.PriorityReason = $"Manual priority {priority}";
        await _db.SaveChangesAsync(cancellationToken);
        return await MapAsync(item, cancellationToken);
    }

    public async Task ProcessNextAsync(CancellationToken cancellationToken = default)
    {
        if (!_queueOptions.Value.Enabled || !_automation.Value.Enabled)
        {
            return;
        }

        var processing = await _db.ApplicationQueueItems
            .CountAsync(q => q.Status == ApplicationQueueStatus.Processing, cancellationToken);
        if (processing >= Math.Max(1, _queueOptions.Value.MaxConcurrent))
        {
            return;
        }

        var now = DateTime.UtcNow;
        var next = await _db.ApplicationQueueItems
            .Where(q => q.Status == ApplicationQueueStatus.Pending
                        && (q.NextAttemptAt == null || q.NextAttemptAt <= now))
            .OrderByDescending(q => q.PriorityScore)
            .ThenBy(q => q.QueuedAt)
            .FirstOrDefaultAsync(cancellationToken);

        if (next is null) return;

        next.Status = ApplicationQueueStatus.Processing;
        next.StartedAt = DateTime.UtcNow;
        next.AttemptCount++;
        await _db.SaveChangesAsync(cancellationToken);
        _logger.LogInformation("QueueProcessingStarted QueueItemId={QueueItemId} ApplicationId={ApplicationId}", next.Id, next.ApplicationId);

        try
        {
            var result = await _applications.RunAsync(next.ApplicationId, dryRun: true, cancellationToken);
            if (result.Outcome == ApplicationAutomationOutcome.ReadyForSubmit)
            {
                next.Status = ApplicationQueueStatus.ReadyForSubmit;
                next.CompletedAt = DateTime.UtcNow;
                _db.ApplicationEvents.Add(Event(next.ApplicationId, ApplicationEventType.DryRunCompleted, "Queue dry-run completed"));
            }
            else if (result.Outcome is ApplicationAutomationOutcome.NeedsReview or ApplicationAutomationOutcome.NeedsManualAction)
            {
                next.Status = ApplicationQueueStatus.NeedsReview;
                next.LastError = result.FailureMessage;
            }
            else if (result.Outcome == ApplicationAutomationOutcome.AlreadyApplied)
            {
                next.Status = ApplicationQueueStatus.Completed;
                next.CompletedAt = DateTime.UtcNow;
            }
            else
            {
                await FailOrRetryAsync(next, result.FailureMessage ?? "Automation failed", cancellationToken);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Queue processing failed for {QueueItemId}", next.Id);
            await FailOrRetryAsync(next, "Transient or unexpected queue processing error.", cancellationToken);
        }

        await _db.SaveChangesAsync(cancellationToken);
        _logger.LogInformation("QueueProcessingCompleted QueueItemId={QueueItemId} Status={Status}", next.Id, next.Status);
    }

    private async Task FailOrRetryAsync(ApplicationQueueItem item, string error, CancellationToken ct)
    {
        item.LastError = error;
        if (item.AttemptCount < _queueOptions.Value.MaxAttempts)
        {
            item.Status = ApplicationQueueStatus.Pending;
            item.NextAttemptAt = DateTime.UtcNow.AddMinutes(_queueOptions.Value.RetryDelayMinutes);
        }
        else
        {
            item.Status = ApplicationQueueStatus.Failed;
            item.CompletedAt = DateTime.UtcNow;
        }

        await Task.CompletedTask;
    }

    private static ApplicationEvent Event(Guid appId, ApplicationEventType type, string notes) => new()
    {
        Id = Guid.NewGuid(),
        ApplicationId = appId,
        EventType = type,
        OccurredAt = DateTime.UtcNow,
        Source = "Queue",
        Notes = notes,
        CreatedAt = DateTime.UtcNow
    };

    private async Task<ApplicationQueueItemDto> MapAsync(ApplicationQueueItem item, CancellationToken ct)
    {
        var app = await _db.Applications.AsNoTracking()
            .Include(a => a.Job)
            .FirstAsync(a => a.Id == item.ApplicationId, ct);
        var match = await _db.JobMatches.AsNoTracking()
            .Where(m => m.JobId == app.JobId && m.CandidateProfileId == app.CandidateProfileId)
            .Select(m => (int?)m.Score)
            .FirstOrDefaultAsync(ct);
        string? cvName = null;
        if (app.SelectedCvVersionId is Guid vid)
        {
            cvName = await _db.CvVersions.AsNoTracking().Where(v => v.Id == vid).Select(v => v.FileName).FirstOrDefaultAsync(ct);
        }

        return new ApplicationQueueItemDto(
            item.Id, item.ApplicationId, item.Priority, item.PriorityScore, item.PriorityReason, item.Status,
            item.QueuedAt, item.StartedAt, item.CompletedAt, item.AttemptCount, item.NextAttemptAt, item.LastError,
            app.Job.Title, app.Job.Company, match, app.Provider, cvName);
    }
}

public static class RoleCategoryNormalizer
{
    public static string Categorize(string? title)
    {
        if (string.IsNullOrWhiteSpace(title)) return "Other";
        var t = title.ToLowerInvariant();
        if (t.Contains("team lead") || t.Contains("tech lead") || t.Contains("technical lead")) return "Team Lead";
        if (t.Contains("engineering manager") || t.Contains("engineering lead") || t.Contains("head of")) return "Engineering Lead";
        if ((t.Contains(".net") || t.Contains("dotnet") || t.Contains("asp.net")) && (t.Contains("backend") || t.Contains("back-end") || t.Contains("api")))
            return ".NET Backend";
        if (t.Contains("full stack") || t.Contains("fullstack") || t.Contains("full-stack")) return "Full Stack";
        if (t.Contains("software engineer") || t.Contains("software developer") || t.Contains(".net") || t.Contains("c#"))
            return "Software Engineer";
        return "Other";
    }
}
