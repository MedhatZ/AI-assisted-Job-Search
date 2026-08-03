using JobAgent.Application.Interfaces;
using JobAgent.Application.Options;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace JobAgent.Application.JobSources;

public sealed record AtsBoardRef(string BoardToken, string? CompanyName, Guid? TargetCompanyId);

/// <summary>
/// Resolves ATS job-board tokens for board-based sources (Greenhouse, Lever, Ashby).
/// Boards come from enabled Target Companies and optional JobSources:{Provider}:Boards config.
/// </summary>
public interface IAtsBoardCatalog
{
    Task<IReadOnlyList<AtsBoardRef>> GetBoardsAsync(string provider, CancellationToken cancellationToken = default);
}

public sealed class AtsBoardCatalog : IAtsBoardCatalog
{
    private readonly IAppDbContext _db;
    private readonly JobSourcesOptions _options;

    public AtsBoardCatalog(IAppDbContext db, IOptions<JobSourcesOptions> options)
    {
        _db = db;
        _options = options.Value;
    }

    public async Task<IReadOnlyList<AtsBoardRef>> GetBoardsAsync(string provider, CancellationToken cancellationToken = default)
    {
        var results = new List<AtsBoardRef>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var configured in GetConfiguredBoards(provider))
        {
            if (string.IsNullOrWhiteSpace(configured.Token) || !seen.Add(configured.Token.Trim()))
                continue;
            results.Add(new AtsBoardRef(configured.Token.Trim(), configured.CompanyName, null));
        }

        var companies = await _db.TargetCompanies.AsNoTracking()
            .Where(c => c.Enabled)
            .OrderByDescending(c => c.Priority)
            .ThenBy(c => c.Name)
            .ToListAsync(cancellationToken);

        foreach (var company in companies)
        {
            if (!MatchesProvider(company.DetectedProvider, company.CareersUrl, company.BoardToken, provider))
                continue;

            var token = !string.IsNullOrWhiteSpace(company.BoardToken)
                ? company.BoardToken.Trim()
                : AtsBoardTokenExtractor.Extract(company.CareersUrl, provider);

            if (string.IsNullOrWhiteSpace(token) || !seen.Add(token))
                continue;

            results.Add(new AtsBoardRef(token, company.Name, company.Id));
        }

        return results;
    }

    private IEnumerable<AtsConfiguredBoard> GetConfiguredBoards(string provider) =>
        provider.ToLowerInvariant() switch
        {
            "greenhouse" => _options.Greenhouse.Boards,
            "lever" => _options.Lever.Boards,
            "ashby" => _options.Ashby.Boards,
            _ => []
        };

    private static bool MatchesProvider(string? detected, string? careersUrl, string? boardToken, string provider)
    {
        if (!string.IsNullOrWhiteSpace(detected))
            return detected.Equals(provider, StringComparison.OrdinalIgnoreCase);

        if (!string.IsNullOrWhiteSpace(careersUrl))
        {
            var inferred = AtsBoardTokenExtractor.InferProvider(careersUrl);
            if (inferred is not null)
                return inferred.Equals(provider, StringComparison.OrdinalIgnoreCase);
        }

        // Explicit board token with unknown provider: only use when caller asks Greenhouse (legacy rows)
        return provider.Equals("Greenhouse", StringComparison.OrdinalIgnoreCase)
               && !string.IsNullOrWhiteSpace(boardToken);
    }
}

public static class AtsBoardTokenExtractor
{
    public static string? InferProvider(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) return null;
        var u = url.ToLowerInvariant();
        if (u.Contains("greenhouse")) return "Greenhouse";
        if (u.Contains("lever.co")) return "Lever";
        if (u.Contains("ashby")) return "Ashby";
        return null;
    }

    public static string? Extract(string? url, string provider)
    {
        if (string.IsNullOrWhiteSpace(url)) return null;
        try
        {
            var uri = new Uri(url.Trim());
            var segments = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
            if (segments.Length == 0) return null;

            // boards.greenhouse.io/{token}[/jobs/...]
            // job-boards.greenhouse.io/{token}
            // jobs.lever.co/{token}
            // jobs.ashbyhq.com/{token}
            if (provider.Equals("Greenhouse", StringComparison.OrdinalIgnoreCase)
                || provider.Equals("Lever", StringComparison.OrdinalIgnoreCase)
                || provider.Equals("Ashby", StringComparison.OrdinalIgnoreCase))
            {
                // embed/job_app?for={token}
                if (segments[0].Equals("embed", StringComparison.OrdinalIgnoreCase))
                {
                    var forIdx = uri.Query.IndexOf("for=", StringComparison.OrdinalIgnoreCase);
                    if (forIdx >= 0)
                    {
                        var raw = uri.Query[(forIdx + 4)..];
                        var amp = raw.IndexOf('&');
                        var value = amp >= 0 ? raw[..amp] : raw;
                        return Uri.UnescapeDataString(value.Trim());
                    }
                }

                return segments[0];
            }

            return segments[^1];
        }
        catch
        {
            return null;
        }
    }
}
