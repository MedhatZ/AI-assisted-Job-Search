using JobAgent.Domain.Enums;

namespace JobAgent.Domain.Entities;

public class Application
{
    public Guid Id { get; set; }
    public Guid JobId { get; set; }
    public Guid CandidateProfileId { get; set; }
    public ApplicationStatus Status { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    public string? Provider { get; set; }
    public Guid? SelectedCvId { get; set; }
    public Guid? LastAutomationRunId { get; set; }
    public DateTime? ReadyForSubmitAt { get; set; }
    public DateTime? AppliedAt { get; set; }
    public string? ExternalConfirmationReference { get; set; }
    public string? FailureCode { get; set; }
    public string? FailureMessage { get; set; }
    public string? FieldSummaryJson { get; set; }
    public string? LastScreenshotStorageKey { get; set; }

    public Guid? SelectedCvVersionId { get; set; }
    public Guid? SelectedCoverLetterId { get; set; }
    public ApplicationOutcome Outcome { get; set; } = ApplicationOutcome.Pending;
    public string? RoleCategory { get; set; }
    public double? EstimatedInterviewProbability { get; set; }
    public Guid? MatchingConfigurationVersionId { get; set; }
    public Guid? ApplicationSnapshotId { get; set; }

    public Job Job { get; set; } = null!;
    public CandidateProfile CandidateProfile { get; set; } = null!;
    public CV? SelectedCv { get; set; }
    public CvVersion? SelectedCvVersion { get; set; }
    public CoverLetterVersion? SelectedCoverLetter { get; set; }
    public ICollection<ApplicationReviewItem> ReviewItems { get; set; } = [];
    public ICollection<ApplicationAutomationRun> AutomationRuns { get; set; } = [];
    public ICollection<ApplicationEvent> Events { get; set; } = [];
}
