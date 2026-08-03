using JobAgent.Application.Common;
using JobAgent.Application.DTOs;
using JobAgent.Application.Interfaces;
using JobAgent.Application.Matching;
using JobAgent.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace JobAgent.Application.Services;

public sealed class ProfileService : IProfileService
{
    private readonly IAppDbContext _db;

    public ProfileService(IAppDbContext db)
    {
        _db = db;
    }

    public async Task<CandidateProfileDto?> GetAsync(CancellationToken cancellationToken = default)
    {
        var profile = await GetTrackedProfileAsync(cancellationToken);
        return profile is null ? null : Map(profile);
    }

    public async Task<CandidateProfileDto> UpsertAsync(
        UpsertCandidateProfileRequest request,
        CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var profile = await GetTrackedProfileAsync(cancellationToken);

        if (profile is null)
        {
            profile = new CandidateProfile
            {
                Id = Guid.NewGuid(),
                CreatedAt = now
            };
            _db.CandidateProfiles.Add(profile);
        }

        profile.FullName = request.FullName.Trim();
        profile.CurrentTitle = request.CurrentTitle.Trim();
        profile.YearsOfExperience = request.YearsOfExperience;
        profile.PreferredWorkMode = request.PreferredWorkMode;
        profile.PreferredLocations = request.PreferredLocations
            .Where(l => !string.IsNullOrWhiteSpace(l))
            .Select(l => l.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        profile.MinimumSalary = request.MinimumSalary;
        profile.Currency = string.IsNullOrWhiteSpace(request.Currency)
            ? null
            : request.Currency.Trim().ToUpperInvariant();
        profile.UpdatedAt = now;

        await _db.SaveChangesAsync(cancellationToken);
        return Map(profile);
    }

    public async Task<CandidateProfileDto> SetSkillsAsync(
        SetCandidateSkillsRequest request,
        CancellationToken cancellationToken = default)
    {
        var profile = await GetTrackedProfileAsync(cancellationToken)
            ?? throw new NotFoundException("Candidate profile not found. Create a profile first.");

        var existing = await _db.CandidateSkills
            .Where(cs => cs.CandidateProfileId == profile.Id)
            .ToListAsync(cancellationToken);
        _db.CandidateSkills.RemoveRange(existing);

        foreach (var item in request.Skills)
        {
            Skill skill;
            if (item.SkillId.HasValue)
            {
                skill = await _db.Skills.FirstOrDefaultAsync(s => s.Id == item.SkillId.Value, cancellationToken)
                    ?? throw new NotFoundException($"Skill '{item.SkillId}' was not found.");
            }
            else
            {
                var name = item.SkillName!.Trim();
                var normalized = TechnologyNormalizer.Normalize(name);
                var existingSkill = await _db.Skills.FirstOrDefaultAsync(s => s.NormalizedName == normalized, cancellationToken);
                if (existingSkill is null)
                {
                    skill = new Skill
                    {
                        Id = Guid.NewGuid(),
                        Name = name,
                        NormalizedName = normalized
                    };
                    _db.Skills.Add(skill);
                }
                else
                {
                    skill = existingSkill;
                }
            }

            _db.CandidateSkills.Add(new CandidateSkill
            {
                CandidateProfileId = profile.Id,
                SkillId = skill.Id,
                YearsOfExperience = item.YearsOfExperience,
                ProficiencyLevel = item.ProficiencyLevel,
                IsCore = item.IsCore,
                Skill = skill,
                CandidateProfile = profile
            });
        }

        profile.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);

        profile = (await GetTrackedProfileAsync(cancellationToken))!;
        return Map(profile);
    }

    private async Task<CandidateProfile?> GetTrackedProfileAsync(CancellationToken cancellationToken)
    {
        return await _db.CandidateProfiles
            .Include(p => p.Skills)
            .ThenInclude(s => s.Skill)
            .OrderBy(p => p.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);
    }

    private static CandidateProfileDto Map(CandidateProfile profile) =>
        new(
            profile.Id,
            profile.FullName,
            profile.CurrentTitle,
            profile.YearsOfExperience,
            profile.PreferredWorkMode,
            profile.PreferredLocations,
            profile.MinimumSalary,
            profile.Currency,
            profile.CreatedAt,
            profile.UpdatedAt,
            profile.Skills
                .OrderByDescending(s => s.IsCore)
                .ThenBy(s => s.Skill.Name)
                .Select(s => new CandidateSkillDto(
                    s.SkillId,
                    s.Skill.Name,
                    s.YearsOfExperience,
                    s.ProficiencyLevel,
                    s.IsCore))
                .ToList());
}
