using JobAgent.Domain.Enums;

namespace JobAgent.Domain.Entities;

public class ApplicationAutomationStep
{
    public Guid Id { get; set; }
    public Guid RunId { get; set; }
    public int Order { get; set; }
    public string Action { get; set; } = string.Empty;
    public string? FieldName { get; set; }
    public AutomationStepResult Result { get; set; }
    public string? Message { get; set; }
    public long DurationMs { get; set; }
    public DateTime CreatedAt { get; set; }

    public ApplicationAutomationRun Run { get; set; } = null!;
}
