using JobAgent.Domain.Enums;

namespace JobAgent.Domain.Entities;

public class CandidateSkill
{
    public Guid CandidateProfileId { get; set; }
    public Guid SkillId { get; set; }
    public decimal YearsOfExperience { get; set; }
    public ProficiencyLevel ProficiencyLevel { get; set; }
    public bool IsCore { get; set; }

    public CandidateProfile CandidateProfile { get; set; } = null!;
    public Skill Skill { get; set; } = null!;
}
