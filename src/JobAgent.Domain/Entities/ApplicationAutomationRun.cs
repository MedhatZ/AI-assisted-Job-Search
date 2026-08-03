using JobAgent.Domain.Enums;

namespace JobAgent.Domain.Entities;

public class ApplicationAutomationRun
{
    public Guid Id { get; set; }
    public Guid ApplicationId { get; set; }
    public string Provider { get; set; } = string.Empty;
    public DateTime StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public AutomationRunStatus Status { get; set; }
    public bool DryRun { get; set; }
    public int StepsCompleted { get; set; }
    public string? FailureCode { get; set; }
    public string? FailureMessage { get; set; }
    public string? FinalUrl { get; set; }
    public string? ScreenshotStorageKey { get; set; }
    public DateTime CreatedAt { get; set; }

    public Application Application { get; set; } = null!;
    public ICollection<ApplicationAutomationStep> Steps { get; set; } = [];
}
