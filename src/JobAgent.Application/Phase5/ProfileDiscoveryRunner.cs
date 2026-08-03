using JobAgent.Application.Interfaces;
using JobAgent.Application.JobSources;
using JobAgent.Application.Options;
using JobAgent.Application.Services;
using JobAgent.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace JobAgent.Application.Phase5;

public sealed class ProfileDiscoveryRunner : IProfileDiscoveryRunner
{
    private readonly IAppDbContext _db;
    private readonly IJobDiscoveryService _discovery;
    private readonly IOptions<JobDiscoveryOptions> _options;
    private readonly ILogger<ProfileDiscoveryRunner> _logger;

    public ProfileDiscoveryRunner(
        IAppDbContext db,
        IJobDiscoveryService discovery,
        IOptions<JobDiscoveryOptions> options,
        ILogger<ProfileDiscoveryRunner> logger)
    {
        _db = db;
        _discovery = discovery;
        _options = options;
        _logger = logger;
    }

    public async Task<DiscoverJobsSummaryDtoLite> RunSearchProfileAsync(Guid profileId, CancellationToken cancellationToken = default)
    {
        var profile = await _db.JobSearchProfiles.FirstOrDefaultAsync(p => p.Id == profileId, cancellationToken)
            ?? throw new Common.NotFoundException($"Search profile '{profileId}' was not found.");

        var titles = JsonList.Parse(profile.TitlesJson);
        var keywords = titles.Count > 0 ? string.Join(" ", titles) : profile.Name;
        var workModes = JsonList.Parse(profile.WorkModesJson);
        WorkMode? workMode = null;
        if (workModes.Count > 0 && Enum.TryParse<WorkMode>(workModes[0], true, out var wm))
        {
            workMode = wm;
        }

        var criteria = new JobSearchCriteria
        {
            Keywords = keywords,
            Locations = JsonList.Parse(profile.LocationsJson),
            WorkMode = workMode,
            MinimumSalary = profile.MinimumSalary,
            MaxResults = _options.Value.MaxResults,
            SearchProfileId = profile.Id,
            RequiredSkills = JsonList.Parse(profile.RequiredSkillsJson),
            ExcludedKeywords = JsonList.Parse(profile.ExcludedKeywordsJson),
            AllowedSources = JsonList.Parse(profile.SourcesJson),
            PrefetchFullBoard = true
        };

        _logger.LogInformation("SearchProfileDiscoveryStarted ProfileId={ProfileId} Name={Name}", profile.Id, profile.Name);
        var summary = await _discovery.DiscoverAsync(criteria, DiscoveryTrigger.Scheduled, cancellationToken);
        profile.LastRunAt = DateTime.UtcNow;
        profile.LastJobsFound = summary.Found;
        profile.LastNewJobs = summary.NewJobs;
        profile.LastQualifiedJobs = summary.Apply + summary.Review;
        profile.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);
        return new DiscoverJobsSummaryDtoLite(summary.Found, summary.NewJobs, summary.Apply + summary.Review);
    }

    public async Task<DiscoverJobsSummaryDtoLite> RunTargetCompaniesAsync(CancellationToken cancellationToken = default)
    {
        var companies = await _db.TargetCompanies.Where(c => c.Enabled).OrderByDescending(c => c.Priority).ToListAsync(cancellationToken);
        var found = 0;
        var neu = 0;
        var qualified = 0;

        foreach (var company in companies)
        {
            if (string.IsNullOrWhiteSpace(company.BoardToken) && string.IsNullOrWhiteSpace(company.CareersUrl))
            {
                continue;
            }

            var provider = company.DetectedProvider
                ?? AtsBoardTokenExtractor.InferProvider(company.CareersUrl)
                ?? "Greenhouse";
            var token = !string.IsNullOrWhiteSpace(company.BoardToken)
                ? company.BoardToken.Trim()
                : AtsBoardTokenExtractor.Extract(company.CareersUrl, provider);
            if (string.IsNullOrWhiteSpace(token))
            {
                _logger.LogWarning(
                    "TargetCompany skipped (no board token): {Company}. Set Board Token or a Greenhouse/Lever/Ashby careers URL.",
                    company.Name);
                continue;
            }

            var allowed = provider switch
            {
                "Lever" => new[] { "Lever" },
                "Ashby" => new[] { "Ashby" },
                "Greenhouse" => new[] { "Greenhouse" },
                _ => new[] { "Greenhouse", "Lever", "Ashby" }
            };

            var criteria = new JobSearchCriteria
            {
                Keywords = null,
                MaxResults = _options.Value.MaxResults,
                TargetCompanyId = company.Id,
                BoardToken = token,
                CompanyName = company.Name,
                AllowedSources = allowed,
                PrefetchFullBoard = true
            };

            try
            {
                var summary = await _discovery.DiscoverAsync(criteria, DiscoveryTrigger.Scheduled, cancellationToken);
                found += summary.Found;
                neu += summary.NewJobs;
                qualified += summary.Apply + summary.Review;
                company.LastCheckedAt = DateTime.UtcNow;
                company.UpdatedAt = DateTime.UtcNow;
                await _db.SaveChangesAsync(cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "TargetCompanyDiscoveryFailed Company={Company}", company.Name);
            }
        }

        return new DiscoverJobsSummaryDtoLite(found, neu, qualified);
    }
}
