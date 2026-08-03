using JobAgent.Domain.Enums;

namespace JobAgent.Domain.Entities;

public class ApplicationAnswer
{
    public Guid Id { get; set; }
    public string Question { get; set; } = string.Empty;
    public string NormalizedQuestion { get; set; } = string.Empty;
    public string Answer { get; set; } = string.Empty;
    public AnswerCategory Category { get; set; }
    public bool IsVerified { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}
