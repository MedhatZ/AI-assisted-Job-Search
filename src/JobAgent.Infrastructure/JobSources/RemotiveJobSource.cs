using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using JobAgent.Application.JobSources;
using JobAgent.Application.Normalization;
using JobAgent.Application.Options;
using JobAgent.Domain.Enums;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace JobAgent.Infrastructure.JobSources;

public sealed class RemotiveJobSource : IJobSource, IApiCallReporter
{
    private readonly HttpClient _httpClient;
    private readonly RemotiveSourceOptions _options;
    private readonly ILogger<RemotiveJobSource> _logger;
    private int _lastApiCalls;

    public RemotiveJobSource(
        HttpClient httpClient,
        IOptions<JobSourcesOptions> options,
        ILogger<RemotiveJobSource> logger)
    {
        _httpClient = httpClient;
        _options = options.Value.Remotive;
        _logger = logger;
    }

    public string Name => "Remotive";

    public int LastApiCalls => _lastApiCalls;

    public async Task<IReadOnlyCollection<JobSourceResult>> SearchAsync(
        JobSearchCriteria criteria,
        CancellationToken cancellationToken = default)
    {
        _lastApiCalls = 0;
        var query = new List<string>();
        if (!string.IsNullOrWhiteSpace(_options.Category))
        {
            query.Add($"category={Uri.EscapeDataString(_options.Category)}");
        }

        var search = !string.IsNullOrWhiteSpace(_options.Search)
            ? _options.Search
            : criteria.Keywords;
        if (!string.IsNullOrWhiteSpace(search))
        {
            query.Add($"search={Uri.EscapeDataString(search)}");
        }

        var url = _options.BaseUrl.TrimEnd('?');
        if (query.Count > 0)
        {
            url += (url.Contains('?') ? "&" : "?") + string.Join("&", query);
        }

        _logger.LogInformation("Fetching Remotive jobs from {Url}", url);
        _lastApiCalls++;

        using var response = await _httpClient.GetAsync(url, cancellationToken);
        response.EnsureSuccessStatusCode();

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        var payload = await JsonSerializer.DeserializeAsync<RemotiveResponse>(stream, SerializerOptions, cancellationToken)
            ?? new RemotiveResponse();

        var jobs = payload.Jobs
            .Select(Map)
            .Where(j => j is not null)
            .Cast<JobSourceResult>()
            .Take(criteria.MaxResults)
            .ToList();

        _logger.LogInformation("Remotive returned {Count} jobs", jobs.Count);
        return jobs;
    }

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private static JobSourceResult? Map(RemotiveJob job)
    {
        if (job.Id is null || string.IsNullOrWhiteSpace(job.Title) || string.IsNullOrWhiteSpace(job.CompanyName))
        {
            return null;
        }

        var description = StripHtml(job.Description ?? string.Empty);
        var location = string.IsNullOrWhiteSpace(job.CandidateRequiredLocation)
            ? "Remote"
            : job.CandidateRequiredLocation.Trim();

        DateTime? postedAt = null;
        if (!string.IsNullOrWhiteSpace(job.PublicationDate) &&
            DateTime.TryParse(job.PublicationDate, out var parsed))
        {
            postedAt = DateTime.SpecifyKind(parsed, DateTimeKind.Utc);
        }

        return new JobSourceResult
        {
            ExternalId = job.Id.Value.ToString(),
            Source = "Remotive",
            Title = job.Title.Trim(),
            Company = job.CompanyName.Trim(),
            Location = location,
            WorkMode = WorkMode.Remote,
            Description = description,
            ApplicationUrl = string.IsNullOrWhiteSpace(job.Url) ? null : job.Url.Trim(),
            SalaryMin = null,
            SalaryMax = null,
            Currency = null,
            PostedAt = postedAt
        };
    }

    private static string StripHtml(string html)
    {
        if (string.IsNullOrWhiteSpace(html))
        {
            return string.Empty;
        }

        var noTags = System.Text.RegularExpressions.Regex.Replace(html, "<[^>]+>", " ");
        return JobNormalizer.NormalizeText(System.Net.WebUtility.HtmlDecode(noTags));
    }

    private sealed class RemotiveResponse
    {
        [JsonPropertyName("jobs")]
        public List<RemotiveJob> Jobs { get; set; } = [];
    }

    private sealed class RemotiveJob
    {
        [JsonPropertyName("id")]
        public long? Id { get; set; }

        [JsonPropertyName("title")]
        public string? Title { get; set; }

        [JsonPropertyName("company_name")]
        public string? CompanyName { get; set; }

        [JsonPropertyName("candidate_required_location")]
        public string? CandidateRequiredLocation { get; set; }

        [JsonPropertyName("description")]
        public string? Description { get; set; }

        [JsonPropertyName("url")]
        public string? Url { get; set; }

        [JsonPropertyName("publication_date")]
        public string? PublicationDate { get; set; }
    }
}
