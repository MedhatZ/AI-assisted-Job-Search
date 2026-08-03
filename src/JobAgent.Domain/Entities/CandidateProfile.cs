using JobAgent.Domain.Enums;

namespace JobAgent.Domain.Entities;

public class CandidateProfile
{
    public Guid Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string CurrentTitle { get; set; } = string.Empty;
    public decimal YearsOfExperience { get; set; }
    public WorkMode PreferredWorkMode { get; set; }
    public List<string> PreferredLocations { get; set; } = [];
    public decimal? MinimumSalary { get; set; }
    public string? Currency { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    public ICollection<CandidateSkill> Skills { get; set; } = [];
    public ICollection<CV> CVs { get; set; } = [];
    public ICollection<JobMatch> Matches { get; set; } = [];
    public ICollection<Application> Applications { get; set; } = [];
}
