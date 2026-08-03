using JobAgent.Domain.Enums;

namespace JobAgent.Domain.Entities;

public class Job
{
    public Guid Id { get; set; }
    public string ExternalId { get; set; } = string.Empty;
    public string Source { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Company { get; set; } = string.Empty;
    public string? Location { get; set; }
    public WorkMode WorkMode { get; set; }
    public string Description { get; set; } = string.Empty;
    public string? ApplicationUrl { get; set; }
    public decimal? SalaryMin { get; set; }
    public decimal? SalaryMax { get; set; }
    public string? Currency { get; set; }
    public DateTime? PostedAt { get; set; }
    public DateTime DiscoveredAt { get; set; }
    public string? NormalizedUrl { get; set; }
    public string ContentHash { get; set; } = string.Empty;

    public DateTime FirstSeenAt { get; set; }
    public DateTime LastSeenAt { get; set; }
    public DateTime? LastVerifiedAt { get; set; }
    public DateTime? ClosedAt { get; set; }
    public JobAvailabilityStatus AvailabilityStatus { get; set; } = JobAvailabilityStatus.Unknown;
    public double? PriorityScore { get; set; }
    public string? PriorityReasonJson { get; set; }
    public Guid? SearchProfileId { get; set; }
    public Guid? TargetCompanyId { get; set; }

    public ICollection<JobMatch> Matches { get; set; } = [];
    public ICollection<Application> Applications { get; set; } = [];
    public ICollection<JobSourceOccurrence> SourceOccurrences { get; set; } = [];
}
