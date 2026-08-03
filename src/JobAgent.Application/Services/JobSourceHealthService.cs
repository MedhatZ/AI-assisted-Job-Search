using JobAgent.Application.Interfaces;
using JobAgent.Application.Options;
using JobAgent.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace JobAgent.Application.Services;

public sealed class JobSourceHealthService : IJobSourceHealthService
{
    private readonly IAppDbContext _db;
    private readonly Phase5Options _options;

    public JobSourceHealthService(IAppDbContext db, IOptions<Phase5Options> options)
    {
        _db = db;
        _options = options.Value;
    }

    public async Task<bool> IsAvailableAsync(string sourceName, CancellationToken cancellationToken = default)
    {
        var record = await _db.JobSourceHealthRecords.AsNoTracking()
            .FirstOrDefaultAsync(r => r.SourceName == sourceName, cancellationToken);
        return record?.CircuitOpenUntil is not DateTime until || until <= DateTime.UtcNow;
    }

    public async Task RecordSuccessAsync(string sourceName, int jobsReturned, long durationMs, CancellationToken cancellationToken = default)
    {
        var record = await GetOrCreateAsync(sourceName, cancellationToken);
        record.LastSuccessAt = DateTime.UtcNow;
        record.SuccessCount++;
        record.LastDurationMs = durationMs;
        record.LastJobsReturned = jobsReturned;
        record.LastError = null;
        record.CircuitOpenUntil = null;
        record.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task RecordFailureAsync(string sourceName, string error, long durationMs, CancellationToken cancellationToken = default)
    {
        var record = await GetOrCreateAsync(sourceName, cancellationToken);
        record.LastFailureAt = DateTime.UtcNow;
        record.FailureCount++;
        record.LastDurationMs = durationMs;
        record.LastError = error.Length <= 2000 ? error : error[..2000];
        record.UpdatedAt = DateTime.UtcNow;

        var noRecentSuccess = record.LastSuccessAt is null ||
                              record.LastSuccessAt < DateTime.UtcNow.AddHours(-1);
        if (noRecentSuccess && record.FailureCount >= _options.CircuitBreakerFailures)
        {
            record.CircuitOpenUntil = DateTime.UtcNow.AddMinutes(_options.CircuitBreakerMinutes);
        }

        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<JobSourceHealthRecord>> ListAsync(CancellationToken cancellationToken = default) =>
        await _db.JobSourceHealthRecords.AsNoTracking().OrderBy(r => r.SourceName).ToListAsync(cancellationToken);

    private async Task<JobSourceHealthRecord> GetOrCreateAsync(string sourceName, CancellationToken cancellationToken)
    {
        var record = await _db.JobSourceHealthRecords.FirstOrDefaultAsync(r => r.SourceName == sourceName, cancellationToken);
        if (record is not null)
        {
            return record;
        }

        record = new JobSourceHealthRecord
        {
            Id = Guid.NewGuid(),
            SourceName = sourceName,
            UpdatedAt = DateTime.UtcNow
        };
        _db.JobSourceHealthRecords.Add(record);
        await _db.SaveChangesAsync(cancellationToken);
        return record;
    }
}
