using JobAgent.Application.Common;
using JobAgent.Application.DTOs;
using JobAgent.Application.Interfaces;
using JobAgent.Application.Matching;
using JobAgent.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace JobAgent.Application.Services;

public sealed class SkillService : ISkillService
{
    private readonly IAppDbContext _db;

    public SkillService(IAppDbContext db)
    {
        _db = db;
    }

    public async Task<IReadOnlyList<SkillDto>> ListAsync(CancellationToken cancellationToken = default)
    {
        return await _db.Skills
            .OrderBy(s => s.Name)
            .Select(s => new SkillDto(s.Id, s.Name))
            .ToListAsync(cancellationToken);
    }

    public async Task<SkillDto> CreateAsync(CreateSkillRequest request, CancellationToken cancellationToken = default)
    {
        var name = request.Name.Trim();
        var normalized = TechnologyNormalizer.Normalize(name);
        var existing = await _db.Skills.FirstOrDefaultAsync(s => s.NormalizedName == normalized, cancellationToken);
        if (existing is not null)
        {
            throw new ConflictException($"Skill '{existing.Name}' already exists.");
        }

        var skill = new Skill
        {
            Id = Guid.NewGuid(),
            Name = name,
            NormalizedName = normalized
        };

        _db.Skills.Add(skill);
        await _db.SaveChangesAsync(cancellationToken);
        return new SkillDto(skill.Id, skill.Name);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var skill = await _db.Skills.FirstOrDefaultAsync(s => s.Id == id, cancellationToken)
            ?? throw new NotFoundException($"Skill '{id}' was not found.");

        var linked = await _db.CandidateSkills.AnyAsync(cs => cs.SkillId == id, cancellationToken);
        if (linked)
        {
            throw new ConflictException("Cannot delete a skill that is assigned to the candidate profile.");
        }

        _db.Skills.Remove(skill);
        await _db.SaveChangesAsync(cancellationToken);
    }
}
