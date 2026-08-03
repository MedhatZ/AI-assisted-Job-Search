using System.Collections.Concurrent;
using JobAgent.Application.JobSources;

namespace JobAgent.Infrastructure.JobSources;

public sealed class JobSourceThrottle : IJobSourceThrottle
{
    private readonly ConcurrentDictionary<string, Gate> _gates = new(StringComparer.OrdinalIgnoreCase);

    public async Task WaitAsync(string source, TimeSpan minimumInterval, CancellationToken cancellationToken = default)
    {
        if (minimumInterval <= TimeSpan.Zero)
            return;

        var gate = _gates.GetOrAdd(source, _ => new Gate());
        await gate.Semaphore.WaitAsync(cancellationToken);
        try
        {
            var elapsed = DateTime.UtcNow - gate.LastCallUtc;
            if (elapsed < minimumInterval)
            {
                await Task.Delay(minimumInterval - elapsed, cancellationToken);
            }

            gate.LastCallUtc = DateTime.UtcNow;
        }
        finally
        {
            gate.Semaphore.Release();
        }
    }

    private sealed class Gate
    {
        public SemaphoreSlim Semaphore { get; } = new(1, 1);
        public DateTime LastCallUtc { get; set; } = DateTime.MinValue;
    }
}
