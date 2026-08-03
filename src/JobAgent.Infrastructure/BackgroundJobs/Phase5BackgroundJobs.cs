using JobAgent.Application.Interfaces;
using JobAgent.Application.Phase5;
using JobAgent.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace JobAgent.Infrastructure.BackgroundJobs;

public sealed class DailyJobAgentBackgroundJob
{
    private readonly IDailyJobAgentService _agent;

    public DailyJobAgentBackgroundJob(IDailyJobAgentService agent) => _agent = agent;

    public Task ExecuteAsync(CancellationToken cancellationToken) => _agent.RunAsync(cancellationToken);
}

public sealed class TargetCompanyDiscoveryJob
{
    private readonly IProfileDiscoveryRunner _runner;

    public TargetCompanyDiscoveryJob(IProfileDiscoveryRunner runner) => _runner = runner;

    public Task ExecuteAsync(CancellationToken cancellationToken) => _runner.RunTargetCompaniesAsync(cancellationToken);
}

public sealed class AvailabilityVerificationJob
{
    private readonly IAppDbContext _db;
    private readonly ILogger<AvailabilityVerificationJob> _logger;

    public AvailabilityVerificationJob(IAppDbContext db, ILogger<AvailabilityVerificationJob> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task ExecuteAsync(CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var staleCutoff = now.AddDays(-60);
        var jobs = await _db.Jobs
            .Where(j => j.AvailabilityStatus != JobAvailabilityStatus.Closed)
            .Where(j => j.LastVerifiedAt == null || j.LastVerifiedAt < now.AddDays(-1))
            .OrderBy(j => j.LastVerifiedAt)
            .Take(250)
            .ToListAsync(cancellationToken);

        foreach (var job in jobs)
        {
            job.LastVerifiedAt = now;
            if ((job.PostedAt ?? job.FirstSeenAt) < staleCutoff)
            {
                job.AvailabilityStatus = JobAvailabilityStatus.Closed;
                job.ClosedAt = now;
            }
            else if (job.AvailabilityStatus == JobAvailabilityStatus.Unknown)
            {
                job.AvailabilityStatus = JobAvailabilityStatus.Open;
            }
        }

        if (jobs.Count > 0)
        {
            await _db.SaveChangesAsync(cancellationToken);
        }

        _logger.LogInformation("Availability verification processed {JobCount} jobs", jobs.Count);
    }
}
