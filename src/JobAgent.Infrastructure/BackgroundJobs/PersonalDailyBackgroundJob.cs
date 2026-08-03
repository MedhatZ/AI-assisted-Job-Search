using JobAgent.Application.Personal;

namespace JobAgent.Infrastructure.BackgroundJobs;

public sealed class PersonalDailyBackgroundJob
{
    private readonly IPersonalDailyRunService _service;

    public PersonalDailyBackgroundJob(IPersonalDailyRunService service) => _service = service;

    public Task ExecuteAsync(CancellationToken cancellationToken) => _service.RunAsync(cancellationToken);
}
