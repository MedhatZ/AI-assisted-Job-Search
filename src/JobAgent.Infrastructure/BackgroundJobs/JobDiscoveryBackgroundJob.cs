using JobAgent.Application.Services;
using JobAgent.Domain.Enums;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace JobAgent.Infrastructure.BackgroundJobs;

public sealed class JobDiscoveryBackgroundJob
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<JobDiscoveryBackgroundJob> _logger;

    public JobDiscoveryBackgroundJob(IServiceScopeFactory scopeFactory, ILogger<JobDiscoveryBackgroundJob> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    public async Task ExecuteAsync(CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Hangfire scheduled discovery starting");
        using var scope = _scopeFactory.CreateScope();
        var discovery = scope.ServiceProvider.GetRequiredService<IJobDiscoveryService>();
        var summary = await discovery.DiscoverAsync(DiscoveryTrigger.Scheduled, cancellationToken);
        _logger.LogInformation(
            "Hangfire scheduled discovery completed. Found={Found} New={New} Dupes={Dupes} Ai={Ai}",
            summary.Found, summary.NewJobs, summary.Duplicates, summary.AiAnalyzed);
    }
}
