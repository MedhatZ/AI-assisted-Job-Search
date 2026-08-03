namespace JobAgent.Application.Phase6;

public interface IRematchQueueService
{
    Task EnqueueJobAsync(Guid jobId, string reason, CancellationToken cancellationToken = default);
    Task<int> EnqueueAllOpenAsync(string reason, CancellationToken cancellationToken = default);
    Task<int> ProcessBatchAsync(int batchSize = 25, CancellationToken cancellationToken = default);
}
public sealed record RuntimeSettingDto(string Key, string Value, DateTime UpdatedAt);
public interface IRuntimeSettingsService
{
    Task<IReadOnlyList<RuntimeSettingDto>> GetAsync(CancellationToken cancellationToken = default);
    Task SetAsync(string key, string value, string? userId = null, CancellationToken cancellationToken = default);
}
public interface IFailedBackgroundTaskService
{
    Task RecordAsync(string taskType, string? referenceId, int attempts, Exception error, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<FailedBackgroundTaskDto>> ListAsync(CancellationToken cancellationToken = default);
    Task RetryAsync(Guid id, CancellationToken cancellationToken = default);
    Task DismissAsync(Guid id, CancellationToken cancellationToken = default);
}
public sealed record FailedBackgroundTaskDto(Guid Id, string TaskType, string? ReferenceId, int Attempts, string LastError, string Status, DateTime FailedAt);
public interface IRetentionCleanupService { Task<int> CleanupAsync(CancellationToken cancellationToken = default); }
