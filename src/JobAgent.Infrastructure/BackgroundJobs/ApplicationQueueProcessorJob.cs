using JobAgent.Application.Options;
using JobAgent.Application.Queue;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace JobAgent.Infrastructure.BackgroundJobs;

public sealed class ApplicationQueueProcessorJob
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IOptions<ApplicationQueueOptions> _options;
    private readonly ILogger<ApplicationQueueProcessorJob> _logger;

    public ApplicationQueueProcessorJob(
        IServiceScopeFactory scopeFactory,
        IOptions<ApplicationQueueOptions> options,
        ILogger<ApplicationQueueProcessorJob> logger)
    {
        _scopeFactory = scopeFactory;
        _options = options;
        _logger = logger;
    }

    public async Task ExecuteAsync(CancellationToken cancellationToken = default)
    {
        if (!_options.Value.Enabled)
        {
            return;
        }

        using var scope = _scopeFactory.CreateScope();
        var queue = scope.ServiceProvider.GetRequiredService<IApplicationQueueService>();
        _logger.LogInformation("Application queue processor tick");
        await queue.ProcessNextAsync(cancellationToken);
    }
}
