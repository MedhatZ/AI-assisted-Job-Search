using JobAgent.Application.Matching;
using JobAgent.Application.Options;

namespace JobAgent.Tests.Matching;

internal sealed class StubMatchingConfigurationProvider(MatchingOptions options) : IMatchingConfigurationProvider
{
    public Guid? ActiveVersionId => null;
    public void Invalidate() { }
    public MatchingOptions PeekActiveOrFallback() => options;
    public Task<MatchingOptions> GetActiveAsync(CancellationToken cancellationToken = default) => Task.FromResult(options);
}
