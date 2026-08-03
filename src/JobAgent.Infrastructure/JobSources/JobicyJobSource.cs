using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using JobAgent.Application.JobSources;
using JobAgent.Application.Normalization;
using JobAgent.Application.Options;
using JobAgent.Domain.Enums;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace JobAgent.Infrastructure.JobSources;

/// <summary>
/// Jobicy remote-jobs API. Genuinely searchable: the <c>tag</c> parameter performs a full-text
/// search and <c>geo</c> restricts the candidate region.
/// Attribution required by the feed's terms is preserved via the original job URL.
/// </summary>
public sealed class JobicyJobSource : ISearchableJobSource
{
    private readonly HttpClient _httpClient;
    private readonly JobicySourceOptions _options;
    private readonly IJobSourceThrottle _throttle;
    private readonly ILogger<JobicyJobSource> _logger;

    public JobicyJobSource(
        HttpClient httpClient,
        IOptions<JobSourcesOptions> options,
        IJobSourceThrottle throttle,
        ILogger<JobicyJobSource> logger)
    {
        _httpClient = httpClient;
        _options = options.Value.Jobicy;
        _throttle = throttle;
        _logger = logger;
    }

    public string Name => "Jobicy";

    public bool Supports(GeoTarget geo) => geo.Scope switch
    {
        RemoteScope.Worldwide => true,
        RemoteScope.Europe => true,
        RemoteScope.Emea => true,
        // Jobicy exposes a fixed geo vocabulary; only countries it actually indexes are supported.
        RemoteScope.Country => geo.Country is not null && SupportedCountries.Contains(geo.Country),
        // No GCC coverage upstream — do not fake it.
        _ => false
    };

    public string BuildRequestKey(JobQuery query) => BuildUrl(query.Term, query.Geo, query.MaxResults);

    public async Task<SourceQueryResult> ExecuteQueryAsync(
        JobQuery query,
        CancellationToken cancellationToken = default)
    {
        var url = BuildUrl(query.Term, query.Geo, query.MaxResults);
        await _throttle.WaitAsync(Name, TimeSpan.FromMilliseconds(Math.Max(0, _options.MinIntervalMs)), cancellationToken);

        try
        {
            using var response = await _httpClient.GetAsync(url, cancellationToken);
            if (response.StatusCode == HttpStatusCode.TooManyRequests)
            {
                _logger.LogWarning("Jobicy rate limited for query '{Term}' ({Geo})", query.Term, query.Geo.Label);
                return SourceQueryResult.Empty(url, "Rate limited (HTTP 429)");
            }

            if (response.StatusCode == HttpStatusCode.BadRequest)
            {
                _logger.LogWarning("Jobicy rejected query '{Term}' ({Geo})", query.Term, query.Geo.Label);
                return new SourceQueryResult([], 1, url, "Upstream rejected the query (HTTP 400)");
            }

            response.EnsureSuccessStatusCode();

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            var payload = await JsonSerializer.DeserializeAsync<JobicyResponse>(stream, SerializerOptions, cancellationToken)
                ?? new JobicyResponse();

            var results = payload.Jobs
                .Select(Map)
                .Where(j => j is not null)
                .Cast<JobSourceResult>()
                .Take(query.MaxResults)
                .ToList();

            _logger.LogInformation(
                "Jobicy query completed Term='{Term}' Geo={Geo} Jobs={Count}",
                query.Term, query.Geo.Label, results.Count);

            return new SourceQueryResult(results, 1, url);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Jobicy query failed Term='{Term}' Geo={Geo}", query.Term, query.Geo.Label);
            return new SourceQueryResult([], 1, url, ex.Message);
        }
    }

    private string BuildUrl(string term, GeoTarget geo, int maxResults)
    {
        var parts = new List<string>
        {
            $"count={Math.Clamp(maxResults, 1, 50)}",
            $"tag={Uri.EscapeDataString(term.ToLowerInvariant())}"
        };

        if (!string.IsNullOrWhiteSpace(_options.Industry))
        {
            parts.Add($"industry={Uri.EscapeDataString(_options.Industry)}");
        }

        var geoValue = ToGeoParameter(geo);
        if (geoValue is not null)
        {
            parts.Add($"geo={Uri.EscapeDataString(geoValue)}");
        }

        return $"{_options.BaseUrl.TrimEnd('?', '&')}?{string.Join("&", parts)}";
    }

    /// <summary>Worldwide means "no geo restriction upstream", so no parameter is sent.</summary>
    private static string? ToGeoParameter(GeoTarget geo) => geo.Scope switch
    {
        RemoteScope.Europe => "europe",
        RemoteScope.Emea => "emea",
        RemoteScope.Country => geo.Country?.ToLowerInvariant(),
        _ => null
    };

    private static readonly HashSet<string> SupportedCountries = new(StringComparer.OrdinalIgnoreCase)
    {
        "Germany", "United Kingdom", "Poland", "Spain", "France", "Netherlands", "Portugal",
        "Italy", "Ireland", "Sweden", "Ukraine", "Canada", "USA", "United States"
    };

    private static JobSourceResult? Map(JobicyJob job)
    {
        if (job.Id is null || string.IsNullOrWhiteSpace(job.JobTitle) || string.IsNullOrWhiteSpace(job.CompanyName))
            return null;

        var description = StripHtml(job.JobDescription ?? job.JobExcerpt ?? string.Empty);
        var location = string.IsNullOrWhiteSpace(job.JobGeo) ? "Remote" : job.JobGeo.Trim();

        return new JobSourceResult
        {
            ExternalId = job.Id.Value.ToString(),
            Source = "Jobicy",
            Title = job.JobTitle.Trim(),
            Company = job.CompanyName.Trim(),
            Location = location,
            WorkMode = WorkMode.Remote,
            Description = description,
            ApplicationUrl = string.IsNullOrWhiteSpace(job.Url) ? null : job.Url.Trim(),
            SalaryMin = job.AnnualSalaryMin,
            SalaryMax = job.AnnualSalaryMax,
            Currency = string.IsNullOrWhiteSpace(job.SalaryCurrency) ? null : job.SalaryCurrency.Trim(),
            PostedAt = ParseDate(job.PubDate)
        };
    }

    private static DateTime? ParseDate(string? value) =>
        DateTime.TryParse(value, out var dt) ? DateTime.SpecifyKind(dt.ToUniversalTime(), DateTimeKind.Utc) : null;

    private static string StripHtml(string html)
    {
        if (string.IsNullOrWhiteSpace(html))
            return string.Empty;

        var noTags = Regex.Replace(html, "<[^>]+>", " ");
        return JobNormalizer.NormalizeText(WebUtility.HtmlDecode(noTags));
    }

    private static readonly JsonSerializerOptions SerializerOptions = new() { PropertyNameCaseInsensitive = true };

    private sealed class JobicyResponse
    {
        [JsonPropertyName("jobCount")] public int JobCount { get; set; }
        [JsonPropertyName("jobs")] public List<JobicyJob> Jobs { get; set; } = [];
    }

    private sealed class JobicyJob
    {
        [JsonPropertyName("id")] public long? Id { get; set; }
        [JsonPropertyName("url")] public string? Url { get; set; }
        [JsonPropertyName("jobTitle")] public string? JobTitle { get; set; }
        [JsonPropertyName("companyName")] public string? CompanyName { get; set; }
        [JsonPropertyName("jobGeo")] public string? JobGeo { get; set; }
        [JsonPropertyName("jobLevel")] public string? JobLevel { get; set; }
        [JsonPropertyName("jobExcerpt")] public string? JobExcerpt { get; set; }
        [JsonPropertyName("jobDescription")] public string? JobDescription { get; set; }
        [JsonPropertyName("pubDate")] public string? PubDate { get; set; }
        [JsonPropertyName("annualSalaryMin")] public decimal? AnnualSalaryMin { get; set; }
        [JsonPropertyName("annualSalaryMax")] public decimal? AnnualSalaryMax { get; set; }
        [JsonPropertyName("salaryCurrency")] public string? SalaryCurrency { get; set; }
    }
}
