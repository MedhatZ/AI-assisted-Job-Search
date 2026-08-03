using JobAgent.Domain.Enums;

namespace JobAgent.Application.JobSources;

public sealed class JobSearchCriteria
{
    public string? Keywords { get; init; }
    public IReadOnlyList<string> Locations { get; init; } = [];
    public WorkMode? WorkMode { get; init; }
    public decimal? MinimumSalary { get; init; }
    public int MaxResults { get; init; } = 50;
    public Guid? SearchProfileId { get; init; }
    public Guid? TargetCompanyId { get; init; }
    public string? BoardToken { get; init; }
    public string? CompanyName { get; init; }
    public IReadOnlyList<string> RequiredSkills { get; init; } = [];
    public IReadOnlyList<string> ExcludedKeywords { get; init; } = [];
    public IReadOnlyList<string> AllowedSources { get; init; } = [];

    /// <summary>
    /// When true, ATS board sources ingest all engineering jobs from configured boards (minus exclusions).
    /// Relevance scoring is deferred to deterministic matching.
    /// </summary>
    public bool PrefetchFullBoard { get; init; }
}

public sealed class JobSourceResult
{
    public required string ExternalId { get; init; }
    public required string Source { get; init; }
    public required string Title { get; init; }
    public required string Company { get; init; }
    public string? Location { get; init; }
    public WorkMode WorkMode { get; init; }
    public required string Description { get; init; }
    public string? ApplicationUrl { get; init; }
    public decimal? SalaryMin { get; init; }
    public decimal? SalaryMax { get; init; }
    public string? Currency { get; init; }
    public DateTime? PostedAt { get; init; }
}

public interface IJobSource
{
    string Name { get; }

    Task<IReadOnlyCollection<JobSourceResult>> SearchAsync(
        JobSearchCriteria criteria,
        CancellationToken cancellationToken = default);
}
