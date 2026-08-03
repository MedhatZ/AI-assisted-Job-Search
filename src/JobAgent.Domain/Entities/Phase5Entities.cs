using JobAgent.Domain.Enums;

namespace JobAgent.Domain.Entities;

public class JobSearchProfile
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public bool Enabled { get; set; } = true;
    public string TitlesJson { get; set; } = "[]";
    public string RequiredSkillsJson { get; set; } = "[]";
    public string PreferredSkillsJson { get; set; } = "[]";
    public string ExcludedKeywordsJson { get; set; } = "[]";
    public string LocationsJson { get; set; } = "[]";
    public string WorkModesJson { get; set; } = "[]";
    public decimal? MinimumSalary { get; set; }
    public string? Seniority { get; set; }
    public string SourcesJson { get; set; } = "[]";
    public int Priority { get; set; } = 50;
    public DateTime? LastRunAt { get; set; }
    public int LastJobsFound { get; set; }
    public int LastNewJobs { get; set; }
    public int LastQualifiedJobs { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public class TargetCompany
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? CareersUrl { get; set; }
    public bool Preferred { get; set; }
    public int Priority { get; set; } = 50;
    public bool Enabled { get; set; } = true;
    public string? DetectedProvider { get; set; }
    public string? BoardToken { get; set; }
    public DateTime? LastCheckedAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public class JobSourceOccurrence
{
    public Guid Id { get; set; }
    public Guid JobId { get; set; }
    public string Source { get; set; } = string.Empty;
    public string ExternalId { get; set; } = string.Empty;
    public string? SourceUrl { get; set; }
    public DateTime FirstSeenAt { get; set; }
    public DateTime LastSeenAt { get; set; }
    public DateTime? PostedAt { get; set; }
    public string? RawMetadataJson { get; set; }

    public Job Job { get; set; } = null!;
}

public class DailyJobAgentRun
{
    public Guid Id { get; set; }
    public DateTime StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public DailyAgentRunStatus Status { get; set; }
    public int JobsDiscovered { get; set; }
    public int NewJobs { get; set; }
    public int QualifiedJobs { get; set; }
    public int HighPriorityJobs { get; set; }
    public int ActionsCreated { get; set; }
    public string? Summary { get; set; }
    public string? ErrorSummary { get; set; }
}

public class DailyActionItem
{
    public Guid Id { get; set; }
    public DateOnly Date { get; set; }
    public DailyActionType Type { get; set; }
    public Guid? JobId { get; set; }
    public Guid? ApplicationId { get; set; }
    public int Priority { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
    public DailyActionStatus Status { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
}

public class MatchingOptimizationSuggestion
{
    public Guid Id { get; set; }
    public string ParameterName { get; set; } = string.Empty;
    public string CurrentValue { get; set; } = string.Empty;
    public string SuggestedValue { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
    public int SampleSize { get; set; }
    public string ObservedMetricsJson { get; set; } = "{}";
    public string? ExpectedEffect { get; set; }
    public double Confidence { get; set; }
    public MatchingSuggestionStatus Status { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ReviewedAt { get; set; }
}

public class MatchingConfigurationVersion
{
    public Guid Id { get; set; }
    public int Version { get; set; }
    public string ConfigurationJson { get; set; } = "{}";
    public string Reason { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime? ActivatedAt { get; set; }
    public string CreatedBy { get; set; } = "System";
    public bool IsActive { get; set; }
}

public class ApplicationResponse
{
    public Guid Id { get; set; }
    public Guid? ApplicationId { get; set; }
    public string? ExternalReference { get; set; }
    public string Source { get; set; } = "ManualImport";
    public string? Sender { get; set; }
    public string? Subject { get; set; }
    public string? Snippet { get; set; }
    public DateTime ReceivedAt { get; set; }
    public ResponseClassification Classification { get; set; }
    public double Confidence { get; set; }
    public ApplicationResponseStatus Status { get; set; }
    public ApplicationOutcome? ProposedOutcome { get; set; }
    public DateTime CreatedAt { get; set; }

    public Application? Application { get; set; }
}

public class AppNotification
{
    public Guid Id { get; set; }
    public NotificationType Type { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public Guid? JobId { get; set; }
    public Guid? ApplicationId { get; set; }
    public bool IsRead { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class ApplicationSnapshot
{
    public Guid Id { get; set; }
    public Guid ApplicationId { get; set; }
    public string JobTitle { get; set; } = string.Empty;
    public string Company { get; set; } = string.Empty;
    public string JobContentHash { get; set; } = string.Empty;
    public int? FinalScore { get; set; }
    public int? DeterministicScore { get; set; }
    public int? AiFitScore { get; set; }
    public Guid? MatchingConfigurationVersionId { get; set; }
    public Guid? CvVersionId { get; set; }
    public Guid? CoverLetterVersionId { get; set; }
    public string? AnswersJson { get; set; }
    public string? Provider { get; set; }
    public DateTime SubmittedAt { get; set; }
    public string SnapshotJson { get; set; } = "{}";

    public Application Application { get; set; } = null!;
}

public class JobSourceHealthRecord
{
    public Guid Id { get; set; }
    public string SourceName { get; set; } = string.Empty;
    public DateTime? LastSuccessAt { get; set; }
    public DateTime? LastFailureAt { get; set; }
    public int SuccessCount { get; set; }
    public int FailureCount { get; set; }
    public long? LastDurationMs { get; set; }
    public int LastJobsReturned { get; set; }
    public string? LastError { get; set; }
    public DateTime? CircuitOpenUntil { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public class AiResultCacheEntry
{
    public Guid Id { get; set; }
    public string CacheKey { get; set; } = string.Empty;
    public AiOperationType OperationType { get; set; }
    public string PromptVersion { get; set; } = "v1";
    public string ResultJson { get; set; } = "{}";
    public DateTime CreatedAt { get; set; }
    public DateTime ExpiresAt { get; set; }
}
