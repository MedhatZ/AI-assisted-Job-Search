using JobAgent.Application.Interfaces;
using JobAgent.Application.Options;
using JobAgent.Application.Phase6;
using JobAgent.Application.Phase5;
using JobAgent.Application.Services;
using JobAgent.Domain.Entities;
using JobAgent.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace JobAgent.Infrastructure.Phase6;

public sealed class RematchQueueService(IAppDbContext db, IJobService jobs, IFailedBackgroundTaskService failedTasks) : IRematchQueueService
{
    public async Task EnqueueJobAsync(Guid jobId, string reason, CancellationToken ct = default)
    {
        if (await db.RematchQueueItems.AnyAsync(x => x.JobId == jobId && (x.Status == RematchQueueStatus.Pending || x.Status == RematchQueueStatus.Processing), ct)) return;
        db.RematchQueueItems.Add(new RematchQueueItem { Id = Guid.NewGuid(), JobId = jobId, Reason = reason, Status = RematchQueueStatus.Pending, CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync(ct);
    }
    public async Task<int> EnqueueAllOpenAsync(string reason, CancellationToken ct = default)
    {
        var jobIds = await db.Jobs.Where(x => x.ClosedAt == null).Select(x => x.Id).ToListAsync(ct);
        var queued = await db.RematchQueueItems.Where(x => x.Status == RematchQueueStatus.Pending || x.Status == RematchQueueStatus.Processing).Select(x => x.JobId).ToListAsync(ct);
        var items = jobIds.Except(queued).Select(id => new RematchQueueItem { Id = Guid.NewGuid(), JobId = id, Reason = reason, Status = RematchQueueStatus.Pending, CreatedAt = DateTime.UtcNow }).ToList();
        db.RematchQueueItems.AddRange(items); await db.SaveChangesAsync(ct); return items.Count;
    }
    public async Task<int> ProcessBatchAsync(int batchSize = 25, CancellationToken ct = default)
    {
        var items = await db.RematchQueueItems.Where(x => x.Status == RematchQueueStatus.Pending).OrderBy(x => x.CreatedAt).Take(batchSize).ToListAsync(ct);
        foreach (var item in items)
        {
            item.Status = RematchQueueStatus.Processing;
            item.Attempts++;
            try
            {
                await jobs.RematchAsync(item.JobId, ct);
                item.Status = RematchQueueStatus.Completed;
                item.ProcessedAt = DateTime.UtcNow;
                item.LastError = null;
            }
            catch (Exception ex)
            {
                item.LastError = ex.Message[..Math.Min(4000, ex.Message.Length)];
                item.Status = item.Attempts >= 3 ? RematchQueueStatus.Failed : RematchQueueStatus.Pending;
                if (item.Status == RematchQueueStatus.Failed)
                    await failedTasks.RecordAsync("rematch", item.JobId.ToString(), item.Attempts, ex, ct);
            }
        }
        await db.SaveChangesAsync(ct);
        return items.Count;
    }
}

public sealed class RuntimeSettingsService(IAppDbContext db) : IRuntimeSettingsService
{
    public async Task<IReadOnlyList<RuntimeSettingDto>> GetAsync(CancellationToken ct = default) =>
        await db.RuntimeSettings.AsNoTracking().OrderBy(x => x.Key).Select(x => new RuntimeSettingDto(x.Key, x.Value, x.UpdatedAt)).ToListAsync(ct);
    public async Task SetAsync(string key, string value, string? userId = null, CancellationToken ct = default)
    {
        var setting = await db.RuntimeSettings.FirstOrDefaultAsync(x => x.Key == key, ct);
        var old = setting?.Value;
        if (setting is null) { setting = new RuntimeSetting { Id = Guid.NewGuid(), Key = key }; db.RuntimeSettings.Add(setting); }
        setting.Value = value; setting.UpdatedAt = DateTime.UtcNow;
        var redact = key.Contains("secret", StringComparison.OrdinalIgnoreCase) || key.Contains("password", StringComparison.OrdinalIgnoreCase) || key.Contains("token", StringComparison.OrdinalIgnoreCase) || key.Contains("key", StringComparison.OrdinalIgnoreCase);
        db.SettingChangeAudits.Add(new SettingChangeAudit { Id = Guid.NewGuid(), UserId = userId, Key = key, OldValue = redact ? "[REDACTED]" : old, NewValue = redact ? "[REDACTED]" : value, ChangedAt = DateTime.UtcNow });
        await db.SaveChangesAsync(ct);
    }
}

public sealed class FailedBackgroundTaskService(IAppDbContext db) : IFailedBackgroundTaskService
{
    public async Task RecordAsync(string taskType, string? referenceId, int attempts, Exception error, CancellationToken ct = default)
    {
        db.FailedBackgroundTasks.Add(new FailedBackgroundTask { Id = Guid.NewGuid(), TaskType = taskType, ReferenceId = referenceId, Attempts = attempts, LastError = error.Message[..Math.Min(4000, error.Message.Length)], Status = FailedBackgroundTaskStatus.Open, FailedAt = DateTime.UtcNow });
        await db.SaveChangesAsync(ct);
    }
    public async Task<IReadOnlyList<FailedBackgroundTaskDto>> ListAsync(CancellationToken ct = default) =>
        await db.FailedBackgroundTasks.AsNoTracking().OrderByDescending(x => x.FailedAt)
            .Select(x => new FailedBackgroundTaskDto(x.Id, x.TaskType, x.ReferenceId, x.Attempts, x.LastError, x.Status.ToString(), x.FailedAt))
            .ToListAsync(ct);
    public async Task RetryAsync(Guid id, CancellationToken ct = default)
    {
        var task = await db.FailedBackgroundTasks.FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new InvalidOperationException("Failed task was not found.");
        task.Status = FailedBackgroundTaskStatus.Retried; task.ResolvedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
    }
    public async Task DismissAsync(Guid id, CancellationToken ct = default)
    {
        var task = await db.FailedBackgroundTasks.FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new InvalidOperationException("Failed task was not found.");
        task.Status = FailedBackgroundTaskStatus.Dismissed; task.ResolvedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
    }
}

public sealed class RetentionCleanupService(IAppDbContext db, IOptions<RetentionOptions> options) : IRetentionCleanupService
{
    public async Task<int> CleanupAsync(CancellationToken ct = default)
    {
        var cutoff = DateTime.UtcNow.AddDays(-Math.Max(1, options.Value.AiCacheDays));
        var expired = await db.AiResultCacheEntries.Where(x => x.ExpiresAt < cutoff).ToListAsync(ct);
        if (!options.Value.DryRun) db.AiResultCacheEntries.RemoveRange(expired);
        if (!options.Value.DryRun) await db.SaveChangesAsync(ct);
        return expired.Count;
    }
}

public sealed class OperationsService(IAppDbContext db) : IOperationsService
{
    public async Task<OperationsSnapshotDto> GetSnapshotAsync(CancellationToken ct = default)
    {
        var sources = await db.JobSourceHealthRecords.AsNoTracking().OrderBy(x => x.SourceName)
            .Select(x => new SourceHealthDto(x.SourceName, x.CircuitOpenUntil == null || x.CircuitOpenUntil < DateTime.UtcNow,
                x.LastSuccessAt, x.LastFailureAt, x.LastError)).ToListAsync(ct);
        var today = DateTime.UtcNow.Date;
        return new OperationsSnapshotDto(
            true, true,
            await db.ApplicationQueueItems.CountAsync(x => x.Status == ApplicationQueueStatus.Pending, ct),
            await db.RematchQueueItems.CountAsync(x => x.Status == RematchQueueStatus.Pending, ct),
            await db.MailboxConnections.CountAsync(x => x.Status == MailboxConnectionStatus.Connected, ct),
            await db.FailedBackgroundTasks.CountAsync(x => x.Status == FailedBackgroundTaskStatus.Open, ct),
            await db.AiUsageRecords.CountAsync(x => x.RequestedAt >= today, ct), sources);
    }
}
