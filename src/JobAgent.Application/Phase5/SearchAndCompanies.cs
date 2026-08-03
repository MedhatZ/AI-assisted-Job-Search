using System.Text.Json;
using JobAgent.Application.Common;
using JobAgent.Application.Interfaces;
using JobAgent.Application.JobSources;
using JobAgent.Application.Options;
using JobAgent.Domain.Entities;
using JobAgent.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace JobAgent.Application.Phase5;

public static class JsonList
{
    public static List<string> Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return [];
        try { return JsonSerializer.Deserialize<List<string>>(json) ?? []; }
        catch { return []; }
    }

    public static string Serialize(IEnumerable<string>? items) =>
        JsonSerializer.Serialize(items?.Where(i => !string.IsNullOrWhiteSpace(i)).Select(i => i.Trim()).Distinct(StringComparer.OrdinalIgnoreCase) ?? []);
}

public sealed record JobSearchProfileDto(
    Guid Id, string Name, bool Enabled, IReadOnlyList<string> Titles, IReadOnlyList<string> RequiredSkills,
    IReadOnlyList<string> PreferredSkills, IReadOnlyList<string> ExcludedKeywords, IReadOnlyList<string> Locations,
    IReadOnlyList<string> WorkModes, decimal? MinimumSalary, string? Seniority, IReadOnlyList<string> Sources,
    int Priority, DateTime? LastRunAt, int LastJobsFound, int LastNewJobs, int LastQualifiedJobs,
    DateTime CreatedAt, DateTime UpdatedAt);

public sealed record UpsertJobSearchProfileRequest(
    string Name, bool Enabled, IReadOnlyList<string>? Titles, IReadOnlyList<string>? RequiredSkills,
    IReadOnlyList<string>? PreferredSkills, IReadOnlyList<string>? ExcludedKeywords, IReadOnlyList<string>? Locations,
    IReadOnlyList<string>? WorkModes, decimal? MinimumSalary, string? Seniority, IReadOnlyList<string>? Sources, int Priority);

public sealed record TargetCompanyDto(
    Guid Id, string Name, string? CareersUrl, bool Preferred, int Priority, bool Enabled,
    string? DetectedProvider, string? BoardToken, DateTime? LastCheckedAt, DateTime CreatedAt, DateTime UpdatedAt);

public sealed record UpsertTargetCompanyRequest(
    string Name, string? CareersUrl, bool Preferred, int Priority, bool Enabled, string? DetectedProvider, string? BoardToken);

public interface IJobSearchProfileService
{
    Task<IReadOnlyList<JobSearchProfileDto>> ListAsync(CancellationToken cancellationToken = default);
    Task<JobSearchProfileDto> CreateAsync(UpsertJobSearchProfileRequest request, CancellationToken cancellationToken = default);
    Task<JobSearchProfileDto> UpdateAsync(Guid id, UpsertJobSearchProfileRequest request, CancellationToken cancellationToken = default);
    Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);
    Task<JobSearchProfileDto> DuplicateAsync(Guid id, CancellationToken cancellationToken = default);
    Task<DiscoverJobsSummaryDtoLite> RunAsync(Guid id, CancellationToken cancellationToken = default);
}

public sealed record DiscoverJobsSummaryDtoLite(int Found, int NewJobs, int Qualified);

public interface ITargetCompanyService
{
    Task<IReadOnlyList<TargetCompanyDto>> ListAsync(CancellationToken cancellationToken = default);
    Task<TargetCompanyDto> CreateAsync(UpsertTargetCompanyRequest request, CancellationToken cancellationToken = default);
    Task<TargetCompanyDto> UpdateAsync(Guid id, UpsertTargetCompanyRequest request, CancellationToken cancellationToken = default);
    Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);
}

public sealed class JobSearchProfileService : IJobSearchProfileService
{
    private readonly IAppDbContext _db;
    private readonly IProfileDiscoveryRunner _runner;

    public JobSearchProfileService(IAppDbContext db, IProfileDiscoveryRunner runner)
    {
        _db = db;
        _runner = runner;
    }

    public async Task<IReadOnlyList<JobSearchProfileDto>> ListAsync(CancellationToken cancellationToken = default) =>
        (await _db.JobSearchProfiles.AsNoTracking().OrderByDescending(p => p.Priority).ToListAsync(cancellationToken))
        .Select(Map).ToList();

    public async Task<JobSearchProfileDto> CreateAsync(UpsertJobSearchProfileRequest request, CancellationToken cancellationToken = default)
    {
        var entity = Apply(new JobSearchProfile { Id = Guid.NewGuid(), CreatedAt = DateTime.UtcNow }, request);
        entity.UpdatedAt = DateTime.UtcNow;
        _db.JobSearchProfiles.Add(entity);
        await _db.SaveChangesAsync(cancellationToken);
        return Map(entity);
    }

    public async Task<JobSearchProfileDto> UpdateAsync(Guid id, UpsertJobSearchProfileRequest request, CancellationToken cancellationToken = default)
    {
        var entity = await _db.JobSearchProfiles.FirstOrDefaultAsync(p => p.Id == id, cancellationToken)
            ?? throw new NotFoundException($"Search profile '{id}' was not found.");
        Apply(entity, request);
        entity.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);
        return Map(entity);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var entity = await _db.JobSearchProfiles.FirstOrDefaultAsync(p => p.Id == id, cancellationToken)
            ?? throw new NotFoundException($"Search profile '{id}' was not found.");
        _db.JobSearchProfiles.Remove(entity);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<JobSearchProfileDto> DuplicateAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var source = await _db.JobSearchProfiles.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id, cancellationToken)
            ?? throw new NotFoundException($"Search profile '{id}' was not found.");
        var copy = new JobSearchProfile
        {
            Id = Guid.NewGuid(),
            Name = source.Name + " (Copy)",
            Enabled = false,
            TitlesJson = source.TitlesJson,
            RequiredSkillsJson = source.RequiredSkillsJson,
            PreferredSkillsJson = source.PreferredSkillsJson,
            ExcludedKeywordsJson = source.ExcludedKeywordsJson,
            LocationsJson = source.LocationsJson,
            WorkModesJson = source.WorkModesJson,
            MinimumSalary = source.MinimumSalary,
            Seniority = source.Seniority,
            SourcesJson = source.SourcesJson,
            Priority = source.Priority,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        _db.JobSearchProfiles.Add(copy);
        await _db.SaveChangesAsync(cancellationToken);
        return Map(copy);
    }

    public Task<DiscoverJobsSummaryDtoLite> RunAsync(Guid id, CancellationToken cancellationToken = default) =>
        _runner.RunSearchProfileAsync(id, cancellationToken);

    private static JobSearchProfile Apply(JobSearchProfile entity, UpsertJobSearchProfileRequest request)
    {
        entity.Name = request.Name.Trim();
        entity.Enabled = request.Enabled;
        entity.TitlesJson = JsonList.Serialize(request.Titles);
        entity.RequiredSkillsJson = JsonList.Serialize(request.RequiredSkills);
        entity.PreferredSkillsJson = JsonList.Serialize(request.PreferredSkills);
        entity.ExcludedKeywordsJson = JsonList.Serialize(request.ExcludedKeywords);
        entity.LocationsJson = JsonList.Serialize(request.Locations);
        entity.WorkModesJson = JsonList.Serialize(request.WorkModes);
        entity.MinimumSalary = request.MinimumSalary;
        entity.Seniority = request.Seniority;
        entity.SourcesJson = JsonList.Serialize(request.Sources);
        entity.Priority = request.Priority;
        return entity;
    }

    private static JobSearchProfileDto Map(JobSearchProfile p) => new(
        p.Id, p.Name, p.Enabled, JsonList.Parse(p.TitlesJson), JsonList.Parse(p.RequiredSkillsJson),
        JsonList.Parse(p.PreferredSkillsJson), JsonList.Parse(p.ExcludedKeywordsJson), JsonList.Parse(p.LocationsJson),
        JsonList.Parse(p.WorkModesJson), p.MinimumSalary, p.Seniority, JsonList.Parse(p.SourcesJson),
        p.Priority, p.LastRunAt, p.LastJobsFound, p.LastNewJobs, p.LastQualifiedJobs, p.CreatedAt, p.UpdatedAt);
}

public sealed class TargetCompanyService : ITargetCompanyService
{
    private readonly IAppDbContext _db;

    public TargetCompanyService(IAppDbContext db) => _db = db;

    public async Task<IReadOnlyList<TargetCompanyDto>> ListAsync(CancellationToken cancellationToken = default) =>
        await _db.TargetCompanies.AsNoTracking().OrderByDescending(c => c.Priority).ThenBy(c => c.Name)
            .Select(c => new TargetCompanyDto(c.Id, c.Name, c.CareersUrl, c.Preferred, c.Priority, c.Enabled,
                c.DetectedProvider, c.BoardToken, c.LastCheckedAt, c.CreatedAt, c.UpdatedAt))
            .ToListAsync(cancellationToken);

    public async Task<TargetCompanyDto> CreateAsync(UpsertTargetCompanyRequest request, CancellationToken cancellationToken = default)
    {
        var provider = DetectProvider(request.CareersUrl, request.DetectedProvider);
        var entity = new TargetCompany
        {
            Id = Guid.NewGuid(),
            Name = request.Name.Trim(),
            CareersUrl = request.CareersUrl,
            Preferred = request.Preferred,
            Priority = request.Priority,
            Enabled = request.Enabled,
            DetectedProvider = provider,
            BoardToken = ResolveBoardToken(request.BoardToken, request.CareersUrl, provider),
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        _db.TargetCompanies.Add(entity);
        await _db.SaveChangesAsync(cancellationToken);
        return Map(entity);
    }

    public async Task<TargetCompanyDto> UpdateAsync(Guid id, UpsertTargetCompanyRequest request, CancellationToken cancellationToken = default)
    {
        var entity = await _db.TargetCompanies.FirstOrDefaultAsync(c => c.Id == id, cancellationToken)
            ?? throw new NotFoundException($"Target company '{id}' was not found.");
        var provider = DetectProvider(request.CareersUrl, request.DetectedProvider);
        entity.Name = request.Name.Trim();
        entity.CareersUrl = request.CareersUrl;
        entity.Preferred = request.Preferred;
        entity.Priority = request.Priority;
        entity.Enabled = request.Enabled;
        entity.DetectedProvider = provider;
        entity.BoardToken = ResolveBoardToken(request.BoardToken, request.CareersUrl, provider);
        entity.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);
        return Map(entity);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var entity = await _db.TargetCompanies.FirstOrDefaultAsync(c => c.Id == id, cancellationToken)
            ?? throw new NotFoundException($"Target company '{id}' was not found.");
        _db.TargetCompanies.Remove(entity);
        await _db.SaveChangesAsync(cancellationToken);
    }

    private static string? DetectProvider(string? url, string? explicitProvider)
    {
        if (!string.IsNullOrWhiteSpace(explicitProvider)) return explicitProvider;
        return AtsBoardTokenExtractor.InferProvider(url)
               ?? (string.IsNullOrWhiteSpace(url) ? null :
                   url.Contains("workday", StringComparison.OrdinalIgnoreCase) || url.Contains("myworkdayjobs", StringComparison.OrdinalIgnoreCase)
                       ? "Workday"
                       : "Generic");
    }

    private static string? ResolveBoardToken(string? explicitToken, string? careersUrl, string? provider)
    {
        if (!string.IsNullOrWhiteSpace(explicitToken))
            return explicitToken.Trim();
        if (string.IsNullOrWhiteSpace(provider))
            return null;
        return AtsBoardTokenExtractor.Extract(careersUrl, provider);
    }

    private static TargetCompanyDto Map(TargetCompany c) =>
        new(c.Id, c.Name, c.CareersUrl, c.Preferred, c.Priority, c.Enabled, c.DetectedProvider, c.BoardToken, c.LastCheckedAt, c.CreatedAt, c.UpdatedAt);
}

public interface IProfileDiscoveryRunner
{
    Task<DiscoverJobsSummaryDtoLite> RunSearchProfileAsync(Guid profileId, CancellationToken cancellationToken = default);
    Task<DiscoverJobsSummaryDtoLite> RunTargetCompaniesAsync(CancellationToken cancellationToken = default);
}
