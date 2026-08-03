using FluentValidation;
using JobAgent.Application.DTOs;
using JobAgent.Domain.Enums;

namespace JobAgent.Application.Validators;

public sealed class UpsertCandidateProfileRequestValidator : AbstractValidator<UpsertCandidateProfileRequest>
{
    public UpsertCandidateProfileRequestValidator()
    {
        RuleFor(x => x.FullName).NotEmpty().MaximumLength(200);
        RuleFor(x => x.CurrentTitle).NotEmpty().MaximumLength(200);
        RuleFor(x => x.YearsOfExperience).GreaterThanOrEqualTo(0).LessThanOrEqualTo(60);
        RuleFor(x => x.PreferredWorkMode).IsInEnum();
        RuleFor(x => x.PreferredLocations).NotNull();
        RuleForEach(x => x.PreferredLocations).NotEmpty().MaximumLength(150);
        RuleFor(x => x.MinimumSalary).GreaterThanOrEqualTo(0).When(x => x.MinimumSalary.HasValue);
        RuleFor(x => x.Currency).MaximumLength(10).When(x => !string.IsNullOrWhiteSpace(x.Currency));
    }
}

public sealed class CreateSkillRequestValidator : AbstractValidator<CreateSkillRequest>
{
    public CreateSkillRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100);
    }
}

public sealed class SetCandidateSkillsRequestValidator : AbstractValidator<SetCandidateSkillsRequest>
{
    public SetCandidateSkillsRequestValidator()
    {
        RuleFor(x => x.Skills).NotNull();
        RuleForEach(x => x.Skills).ChildRules(skill =>
        {
            skill.RuleFor(s => s.YearsOfExperience).GreaterThanOrEqualTo(0).LessThanOrEqualTo(60);
            skill.RuleFor(s => s.ProficiencyLevel).IsInEnum();
            skill.RuleFor(s => s)
                .Must(s => s.SkillId.HasValue || !string.IsNullOrWhiteSpace(s.SkillName))
                .WithMessage("Either SkillId or SkillName is required.");
        });
    }
}

public sealed class UpdateJobDecisionRequestValidator : AbstractValidator<UpdateJobDecisionRequest>
{
    public UpdateJobDecisionRequestValidator()
    {
        RuleFor(x => x.Decision).IsInEnum();
    }
}

public sealed class UpdateApplicationStatusRequestValidator : AbstractValidator<UpdateApplicationStatusRequest>
{
    public UpdateApplicationStatusRequestValidator()
    {
        RuleFor(x => x.Status).IsInEnum();
    }
}
