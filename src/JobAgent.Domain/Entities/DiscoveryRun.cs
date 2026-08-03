using JobAgent.Domain.Enums;

namespace JobAgent.Domain.Entities;

public class DiscoveryRun
{
    public Guid Id { get; set; }
    public DateTime StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public DiscoveryRunStatus Status { get; set; }
    public DiscoveryTrigger TriggeredBy { get; set; }
    public int ProvidersAttempted { get; set; }
    public int JobsFound { get; set; }
    public int NewJobs { get; set; }
    public int Duplicates { get; set; }
    public int AiAnalyzed { get; set; }
    public int ApplyCount { get; set; }
    public int ReviewCount { get; set; }
    public int SkipCount { get; set; }
    public string? ErrorSummary { get; set; }

    /// <summary>Duplicates discarded inside the run before any relevance or scoring work.</summary>
    public int DuplicatesPreRelevance { get; set; }

    public int ApiCalls { get; set; }
    public int QueriesExecuted { get; set; }
    public int DotNetEvidence { get; set; }
    public int GeoEligible { get; set; }
    public int RelevantCount { get; set; }

    public ICollection<DiscoveryProviderRun> ProviderRuns { get; set; } = [];
    public ICollection<DiscoveryQueryRun> QueryRuns { get; set; } = [];
}

public class DiscoveryProviderRun
{
    public Guid Id { get; set; }
    public Guid DiscoveryRunId { get; set; }
    public string ProviderName { get; set; } = string.Empty;

    /// <summary>Searchable, Board or Feed — how the source was driven this run.</summary>
    public string SourceKind { get; set; } = "Feed";

    public int Found { get; set; }
    public int NewJobs { get; set; }
    public int Duplicates { get; set; }
    public int DuplicatesPreRelevance { get; set; }
    public int DotNetEvidence { get; set; }
    public int GeoEligible { get; set; }
    public int Relevant { get; set; }
    public int AiCandidates { get; set; }
    public int ApiCalls { get; set; }
    public int QueriesExecuted { get; set; }
    public long DurationMs { get; set; }
    public bool Failed { get; set; }
    public string? ErrorMessage { get; set; }
    public DateTime StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }

    public DiscoveryRun DiscoveryRun { get; set; } = null!;
}

/// <summary>Per-query funnel row: one focused search term against one geography.</summary>
public class DiscoveryQueryRun
{
    public Guid Id { get; set; }
    public Guid DiscoveryRunId { get; set; }
    public string ProviderName { get; set; } = string.Empty;
    public string Family { get; set; } = string.Empty;
    public string Term { get; set; } = string.Empty;
    public string GeoLabel { get; set; } = string.Empty;
    public Guid? SearchProfileId { get; set; }
    public string? ProfileName { get; set; }
    public int Fetched { get; set; }
    public int UniqueNew { get; set; }
    public int DotNetEvidence { get; set; }
    public int GeoEligible { get; set; }
    public int Relevant { get; set; }
    public int ApiCalls { get; set; }
    public long DurationMs { get; set; }
    public bool Failed { get; set; }
    public string? ErrorMessage { get; set; }
    public DateTime StartedAt { get; set; }

    public DiscoveryRun DiscoveryRun { get; set; } = null!;
}
