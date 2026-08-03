using JobAgent.Domain.Enums;

namespace JobAgent.Domain.Entities;

public class CvVersion
{
    public Guid Id { get; set; }
    public Guid CandidateProfileId { get; set; }
    public Guid SourceCvId { get; set; }
    public Guid? JobId { get; set; }
    public CvVersionType VersionType { get; set; }
    public DocumentVersionStatus Status { get; set; }
    public string FileName { get; set; } = string.Empty;
    public string StorageKey { get; set; } = string.Empty;
    public string ContentType { get; set; } = "application/vnd.openxmlformats-officedocument.wordprocessingml.document";
    public long FileSizeBytes { get; set; }
    public string? GeneratedBy { get; set; }
    public string? Model { get; set; }
    public string? PromptVersion { get; set; }
    public string ContentHash { get; set; } = string.Empty;
    public string? StructuredContentJson { get; set; }
    public string? ChangeSummaryJson { get; set; }
    public string? ValidationIssuesJson { get; set; }
    public string? Notes { get; set; }
    public bool IsImmutable { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public DateTime? RejectedAt { get; set; }

    public CandidateProfile CandidateProfile { get; set; } = null!;
    public CV SourceCv { get; set; } = null!;
    public Job? Job { get; set; }
}

public class CandidateFact
{
    public Guid Id { get; set; }
    public Guid CandidateProfileId { get; set; }
    public Guid? SourceCvId { get; set; }
    public CandidateFactSection Section { get; set; }
    public string Label { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
    public CandidateFactProvenance Provenance { get; set; }
    public CandidateFactVerification Verification { get; set; }
    public string? Notes { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    public CandidateProfile CandidateProfile { get; set; } = null!;
}

public class CoverLetterVersion
{
    public Guid Id { get; set; }
    public Guid CandidateProfileId { get; set; }
    public Guid JobId { get; set; }
    public DocumentVersionStatus Status { get; set; }
    public string Content { get; set; } = string.Empty;
    public string? Provider { get; set; }
    public string? Model { get; set; }
    public string? PromptVersion { get; set; }
    public int? PromptTokens { get; set; }
    public int? CompletionTokens { get; set; }
    public decimal? EstimatedCost { get; set; }
    public string? ValidationIssuesJson { get; set; }
    public string ContentHash { get; set; } = string.Empty;
    public bool IsImmutable { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public DateTime? RejectedAt { get; set; }

    public CandidateProfile CandidateProfile { get; set; } = null!;
    public Job Job { get; set; } = null!;
}

public class ApplicationQueueItem
{
    public Guid Id { get; set; }
    public Guid ApplicationId { get; set; }
    public int Priority { get; set; }
    public double PriorityScore { get; set; }
    public string? PriorityReason { get; set; }
    public ApplicationQueueStatus Status { get; set; }
    public DateTime QueuedAt { get; set; }
    public DateTime? StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public int AttemptCount { get; set; }
    public DateTime? NextAttemptAt { get; set; }
    public string? LastError { get; set; }

    public Application Application { get; set; } = null!;
}

public class ApplicationEvent
{
    public Guid Id { get; set; }
    public Guid ApplicationId { get; set; }
    public ApplicationEventType EventType { get; set; }
    public DateTime OccurredAt { get; set; }
    public string Source { get; set; } = "Manual";
    public string? Notes { get; set; }
    public DateTime CreatedAt { get; set; }

    public Application Application { get; set; } = null!;
}
