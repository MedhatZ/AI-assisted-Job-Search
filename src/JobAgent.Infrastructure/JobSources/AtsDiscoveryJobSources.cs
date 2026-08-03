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

public sealed class GreenhouseJobSource : IBoardJobSource, IApiCallReporter
{
    private readonly HttpClient _httpClient;
    private readonly AtsBoardSourceOptions _options;
    private readonly IAtsBoardCatalog _boards;
    private readonly ILogger<GreenhouseJobSource> _logger;
    private int _lastApiCalls;

    public GreenhouseJobSource(
        HttpClient httpClient,
        IOptions<JobSourcesOptions> options,
        IAtsBoardCatalog boards,
        ILogger<GreenhouseJobSource> logger)
    {
        _httpClient = httpClient;
        _options = options.Value.Greenhouse;
        _boards = boards;
        _logger = logger;
    }

    public string Name => "Greenhouse";

    public int LastApiCalls => _lastApiCalls;

    public async Task<IReadOnlyCollection<JobSourceResult>> SearchAsync(
        JobSearchCriteria criteria,
        CancellationToken cancellationToken = default)
    {
        _lastApiCalls = 0;
        var boards = await ResolveBoardsAsync(criteria, cancellationToken);
        if (boards.Count == 0)
        {
            _logger.LogWarning(
                "Greenhouse discovery skipped: no board tokens. Add Target Companies with a Greenhouse careers URL/board token, or configure JobSources:Greenhouse:Boards.");
            return [];
        }

        var aggregated = new List<JobSourceResult>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var perBoardLimit = ResolvePerBoardLimit(criteria);

        foreach (var board in boards)
        {
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                var jobs = await FetchBoardAsync(board, criteria, perBoardLimit, cancellationToken);
                foreach (var job in jobs)
                {
                    if (!seen.Add(job.ExternalId))
                        continue;
                    aggregated.Add(job);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "Greenhouse board fetch failed for {Board}", board.BoardToken);
            }
        }

        _logger.LogInformation(
            "Greenhouse discovery completed Boards={BoardCount} Jobs={JobCount}",
            boards.Count, aggregated.Count);
        return aggregated;
    }

    private int ResolvePerBoardLimit(JobSearchCriteria criteria)
    {
        if (criteria.PrefetchFullBoard || criteria.SearchProfileId is not null || string.IsNullOrWhiteSpace(criteria.BoardToken))
            return Math.Clamp(_options.MaxJobsPerBoard, 5, 200);

        return Math.Clamp(criteria.MaxResults, 1, 200);
    }

    private async Task<IReadOnlyList<AtsBoardRef>> ResolveBoardsAsync(
        JobSearchCriteria criteria,
        CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(criteria.BoardToken))
        {
            return [new AtsBoardRef(criteria.BoardToken.Trim(), criteria.CompanyName, criteria.TargetCompanyId)];
        }

        return await _boards.GetBoardsAsync(Name, cancellationToken);
    }

    private async Task<IReadOnlyList<JobSourceResult>> FetchBoardAsync(
        AtsBoardRef board,
        JobSearchCriteria criteria,
        int maxResults,
        CancellationToken cancellationToken)
    {
        var url = $"https://boards-api.greenhouse.io/v1/boards/{Uri.EscapeDataString(board.BoardToken)}/jobs?content=true";
        _logger.LogInformation("Fetching Greenhouse board {Board} Company={Company}", board.BoardToken, board.CompanyName);
        _lastApiCalls++;

        using var response = await _httpClient.GetAsync(url, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            _logger.LogWarning(
                "Greenhouse board {Board} returned {StatusCode}",
                board.BoardToken, (int)response.StatusCode);
            response.EnsureSuccessStatusCode();
        }

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        var payload = await JsonSerializer.DeserializeAsync<GreenhouseResponse>(stream, SerializerOptions, cancellationToken)
            ?? new GreenhouseResponse();

        return payload.Jobs
            .Select(j => Map(j, board.CompanyName))
            .Where(j => j is not null)
            .Cast<JobSourceResult>()
            .Where(j => AtsJobPrefetchFilter.ShouldInclude(j, criteria))
            .Take(maxResults)
            .ToList();
    }

    private static JobSourceResult? Map(GreenhouseJob job, string? companyOverride)
    {
        if (job.Id is null || string.IsNullOrWhiteSpace(job.Title))
            return null;

        var location = job.Location?.Name;
        var description = StripHtml(job.Content ?? string.Empty);
        return new JobSourceResult
        {
            ExternalId = job.Id.Value.ToString(),
            Source = "Greenhouse",
            Title = job.Title.Trim(),
            Company = string.IsNullOrWhiteSpace(companyOverride) ? (job.CompanyName ?? "Unknown") : companyOverride.Trim(),
            Location = location,
            WorkMode = JobNormalizer.ParseWorkMode($"{location} {description}"),
            Description = description,
            ApplicationUrl = string.IsNullOrWhiteSpace(job.AbsoluteUrl) ? null : job.AbsoluteUrl.Trim(),
            PostedAt = ParseDate(job.UpdatedAt)
        };
    }

    private static DateTime? ParseDate(string? value) =>
        DateTime.TryParse(value, out var dt) ? DateTime.SpecifyKind(dt, DateTimeKind.Utc) : null;

    private static string StripHtml(string html)
    {
        var noTags = Regex.Replace(html ?? string.Empty, "<[^>]+>", " ");
        return JobNormalizer.NormalizeText(System.Net.WebUtility.HtmlDecode(noTags));
    }

    private static readonly JsonSerializerOptions SerializerOptions = new() { PropertyNameCaseInsensitive = true };

    private sealed class GreenhouseResponse
    {
        [JsonPropertyName("jobs")]
        public List<GreenhouseJob> Jobs { get; set; } = [];
    }

    private sealed class GreenhouseJob
    {
        [JsonPropertyName("id")] public long? Id { get; set; }
        [JsonPropertyName("title")] public string? Title { get; set; }
        [JsonPropertyName("absolute_url")] public string? AbsoluteUrl { get; set; }
        [JsonPropertyName("updated_at")] public string? UpdatedAt { get; set; }
        [JsonPropertyName("content")] public string? Content { get; set; }
        [JsonPropertyName("company_name")] public string? CompanyName { get; set; }
        [JsonPropertyName("location")] public GreenhouseLocation? Location { get; set; }
    }

    private sealed class GreenhouseLocation
    {
        [JsonPropertyName("name")] public string? Name { get; set; }
    }
}

public sealed class LeverJobSource : IBoardJobSource, IApiCallReporter
{
    private readonly HttpClient _httpClient;
    private readonly IAtsBoardCatalog _boards;
    private readonly ILogger<LeverJobSource> _logger;
    private int _lastApiCalls;

    public LeverJobSource(HttpClient httpClient, IAtsBoardCatalog boards, ILogger<LeverJobSource> logger)
    {
        _httpClient = httpClient;
        _boards = boards;
        _logger = logger;
    }

    public string Name => "Lever";

    public int LastApiCalls => _lastApiCalls;

    public async Task<IReadOnlyCollection<JobSourceResult>> SearchAsync(
        JobSearchCriteria criteria,
        CancellationToken cancellationToken = default)
    {
        _lastApiCalls = 0;
        var boards = await ResolveBoardsAsync(criteria, cancellationToken);
        if (boards.Count == 0)
        {
            _logger.LogWarning(
                "Lever discovery skipped: no board tokens. Add Target Companies with a Lever careers URL/board token, or configure JobSources:Lever:Boards.");
            return [];
        }

        var aggregated = new List<JobSourceResult>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var board in boards)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (aggregated.Count >= criteria.MaxResults)
                break;

            try
            {
                var jobs = await FetchBoardAsync(board, criteria, cancellationToken);
                foreach (var job in jobs)
                {
                    if (!seen.Add(job.ExternalId))
                        continue;
                    aggregated.Add(job);
                    if (aggregated.Count >= criteria.MaxResults)
                        break;
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "Lever board fetch failed for {Board}", board.BoardToken);
            }
        }

        return aggregated;
    }

    private async Task<IReadOnlyList<AtsBoardRef>> ResolveBoardsAsync(
        JobSearchCriteria criteria,
        CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(criteria.BoardToken))
            return [new AtsBoardRef(criteria.BoardToken.Trim(), criteria.CompanyName, criteria.TargetCompanyId)];
        return await _boards.GetBoardsAsync(Name, cancellationToken);
    }

    private async Task<IReadOnlyList<JobSourceResult>> FetchBoardAsync(
        AtsBoardRef board,
        JobSearchCriteria criteria,
        CancellationToken cancellationToken)
    {
        var url = $"https://api.lever.co/v0/postings/{Uri.EscapeDataString(board.BoardToken)}?mode=json";
        _logger.LogInformation("Fetching Lever board {Board}", board.BoardToken);
        _lastApiCalls++;

        using var response = await _httpClient.GetAsync(url, cancellationToken);
        response.EnsureSuccessStatusCode();
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        var jobs = await JsonSerializer.DeserializeAsync<List<LeverJob>>(stream, SerializerOptions, cancellationToken) ?? [];

        return jobs.Select(j => Map(j, board.CompanyName ?? board.BoardToken))
            .Where(j => j is not null)
            .Cast<JobSourceResult>()
            .Take(criteria.MaxResults)
            .ToList();
    }

    private static JobSourceResult? Map(LeverJob job, string company)
    {
        if (string.IsNullOrWhiteSpace(job.Id) || string.IsNullOrWhiteSpace(job.Text))
            return null;

        var description = StripHtml(job.DescriptionPlain ?? job.Description ?? string.Empty);
        return new JobSourceResult
        {
            ExternalId = job.Id,
            Source = "Lever",
            Title = job.Text.Trim(),
            Company = company.Trim(),
            Location = job.Categories?.Location,
            WorkMode = JobNormalizer.ParseWorkMode($"{job.Categories?.Location} {job.WorkplaceType} {description}"),
            Description = description,
            ApplicationUrl = string.IsNullOrWhiteSpace(job.HostedUrl) ? job.ApplyUrl : job.HostedUrl,
            PostedAt = job.CreatedAt is long ms
                ? DateTimeOffset.FromUnixTimeMilliseconds(ms).UtcDateTime
                : null
        };
    }

    private static string StripHtml(string html)
    {
        var noTags = Regex.Replace(html ?? string.Empty, "<[^>]+>", " ");
        return JobNormalizer.NormalizeText(System.Net.WebUtility.HtmlDecode(noTags));
    }

    private static readonly JsonSerializerOptions SerializerOptions = new() { PropertyNameCaseInsensitive = true };

    private sealed class LeverJob
    {
        [JsonPropertyName("id")] public string? Id { get; set; }
        [JsonPropertyName("text")] public string? Text { get; set; }
        [JsonPropertyName("description")] public string? Description { get; set; }
        [JsonPropertyName("descriptionPlain")] public string? DescriptionPlain { get; set; }
        [JsonPropertyName("hostedUrl")] public string? HostedUrl { get; set; }
        [JsonPropertyName("applyUrl")] public string? ApplyUrl { get; set; }
        [JsonPropertyName("createdAt")] public long? CreatedAt { get; set; }
        [JsonPropertyName("workplaceType")] public string? WorkplaceType { get; set; }
        [JsonPropertyName("categories")] public LeverCategories? Categories { get; set; }
    }

    private sealed class LeverCategories
    {
        [JsonPropertyName("location")] public string? Location { get; set; }
    }
}

public sealed class AshbyJobSource : IBoardJobSource, IApiCallReporter
{
    private readonly HttpClient _httpClient;
    private readonly IAtsBoardCatalog _boards;
    private readonly ILogger<AshbyJobSource> _logger;
    private int _lastApiCalls;

    public AshbyJobSource(HttpClient httpClient, IAtsBoardCatalog boards, ILogger<AshbyJobSource> logger)
    {
        _httpClient = httpClient;
        _boards = boards;
        _logger = logger;
    }

    public string Name => "Ashby";

    public int LastApiCalls => _lastApiCalls;

    public async Task<IReadOnlyCollection<JobSourceResult>> SearchAsync(
        JobSearchCriteria criteria,
        CancellationToken cancellationToken = default)
    {
        _lastApiCalls = 0;
        var boards = await ResolveBoardsAsync(criteria, cancellationToken);
        if (boards.Count == 0)
        {
            _logger.LogWarning(
                "Ashby discovery skipped: no board tokens. Add Target Companies with an Ashby careers URL/board token, or configure JobSources:Ashby:Boards.");
            return [];
        }

        var aggregated = new List<JobSourceResult>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var board in boards)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (aggregated.Count >= criteria.MaxResults)
                break;

            try
            {
                var jobs = await FetchBoardAsync(board, criteria, cancellationToken);
                foreach (var job in jobs)
                {
                    if (!seen.Add(job.ExternalId))
                        continue;
                    aggregated.Add(job);
                    if (aggregated.Count >= criteria.MaxResults)
                        break;
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "Ashby board fetch failed for {Board}", board.BoardToken);
            }
        }

        return aggregated;
    }

    private async Task<IReadOnlyList<AtsBoardRef>> ResolveBoardsAsync(
        JobSearchCriteria criteria,
        CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(criteria.BoardToken))
            return [new AtsBoardRef(criteria.BoardToken.Trim(), criteria.CompanyName, criteria.TargetCompanyId)];
        return await _boards.GetBoardsAsync(Name, cancellationToken);
    }

    private async Task<IReadOnlyList<JobSourceResult>> FetchBoardAsync(
        AtsBoardRef board,
        JobSearchCriteria criteria,
        CancellationToken cancellationToken)
    {
        var url = $"https://api.ashbyhq.com/posting-api/job-board/{Uri.EscapeDataString(board.BoardToken)}?includeCompensation=true";
        _logger.LogInformation("Fetching Ashby board {Board}", board.BoardToken);
        _lastApiCalls++;

        using var response = await _httpClient.GetAsync(url, cancellationToken);
        response.EnsureSuccessStatusCode();
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        var payload = await JsonSerializer.DeserializeAsync<AshbyResponse>(stream, SerializerOptions, cancellationToken)
            ?? new AshbyResponse();

        return payload.Jobs
            .Select(j => Map(j, board.CompanyName ?? board.BoardToken))
            .Where(j => j is not null)
            .Cast<JobSourceResult>()
            .Take(criteria.MaxResults)
            .ToList();
    }

    private static JobSourceResult? Map(AshbyJob job, string company)
    {
        if (string.IsNullOrWhiteSpace(job.Id) || string.IsNullOrWhiteSpace(job.Title))
            return null;

        var description = StripHtml(job.DescriptionHtml ?? job.DescriptionPlain ?? string.Empty);
        return new JobSourceResult
        {
            ExternalId = job.Id,
            Source = "Ashby",
            Title = job.Title.Trim(),
            Company = company.Trim(),
            Location = job.Location,
            WorkMode = JobNormalizer.ParseWorkMode($"{job.Location} {job.WorkplaceType} {description}"),
            Description = description,
            ApplicationUrl = job.JobUrl ?? job.ApplyUrl,
            PostedAt = ParseDate(job.PublishedAt)
        };
    }

    private static DateTime? ParseDate(string? value) =>
        DateTime.TryParse(value, out var dt) ? DateTime.SpecifyKind(dt, DateTimeKind.Utc) : null;

    private static string StripHtml(string html)
    {
        var noTags = Regex.Replace(html ?? string.Empty, "<[^>]+>", " ");
        return JobNormalizer.NormalizeText(System.Net.WebUtility.HtmlDecode(noTags));
    }

    private static readonly JsonSerializerOptions SerializerOptions = new() { PropertyNameCaseInsensitive = true };

    private sealed class AshbyResponse
    {
        [JsonPropertyName("jobs")]
        public List<AshbyJob> Jobs { get; set; } = [];
    }

    private sealed class AshbyJob
    {
        [JsonPropertyName("id")] public string? Id { get; set; }
        [JsonPropertyName("title")] public string? Title { get; set; }
        [JsonPropertyName("location")] public string? Location { get; set; }
        [JsonPropertyName("workplaceType")] public string? WorkplaceType { get; set; }
        [JsonPropertyName("descriptionHtml")] public string? DescriptionHtml { get; set; }
        [JsonPropertyName("descriptionPlain")] public string? DescriptionPlain { get; set; }
        [JsonPropertyName("jobUrl")] public string? JobUrl { get; set; }
        [JsonPropertyName("applyUrl")] public string? ApplyUrl { get; set; }
        [JsonPropertyName("publishedAt")] public string? PublishedAt { get; set; }
    }
}
