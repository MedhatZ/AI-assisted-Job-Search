namespace JobAgent.Application.JobSources;

/// <summary>
/// Enforces a minimum interval between upstream calls per source. Jobicy returns HTTP 429 when
/// queried too quickly, and public government APIs should be called politely.
/// </summary>
public interface IJobSourceThrottle
{
    Task WaitAsync(string source, TimeSpan minimumInterval, CancellationToken cancellationToken = default);
}
