using JobAgent.Application.JobSources;
using JobAgent.Domain.Entities;

namespace JobAgent.Application.Interfaces;

public interface IJobNormalizer
{
    Job Normalize(JobSourceResult sourceResult);
}

public interface IDuplicateDetectionService
{
    Task<Job?> FindDuplicateAsync(Job candidate, CancellationToken cancellationToken = default);
}

public interface IJobSourceHealthService
{
    Task<bool> IsAvailableAsync(string sourceName, CancellationToken cancellationToken = default);
    Task RecordSuccessAsync(string sourceName, int jobsReturned, long durationMs, CancellationToken cancellationToken = default);
    Task RecordFailureAsync(string sourceName, string error, long durationMs, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<JobSourceHealthRecord>> ListAsync(CancellationToken cancellationToken = default);
}

public interface IFileStorage
{
    Task<string> SaveAsync(Stream content, string fileName, string contentType, CancellationToken cancellationToken = default);
    Task<Stream> OpenReadAsync(string storageKey, CancellationToken cancellationToken = default);
    Task DeleteAsync(string storageKey, CancellationToken cancellationToken = default);
}
