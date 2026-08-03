using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using JobAgent.Application.JobSources;
using JobAgent.Application.Matching;
using JobAgent.Application.Normalization;
using JobAgent.Application.Options;
using JobAgent.Domain.Enums;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace JobAgent.Infrastructure.JobSources;

/// <summary>
/// Bundesagentur für Arbeit (Arbeitsagentur) Jobsuche API — the only genuinely searchable German
/// job source available without a commercial licence. Germany-only by design.
/// </summary>
public sealed class ArbeitsagenturJobSource : ISearchableJobSource
{
    private readonly HttpClient _httpClient;
    private readonly ArbeitsagenturSourceOptions _options;
    private readonly IJobSourceThrottle _throttle;
    private readonly ILogger<ArbeitsagenturJobSource> _logger;

    public ArbeitsagenturJobSource(
        HttpClient httpClient,
        IOptions<JobSourcesOptions> options,
        IJobSourceThrottle throttle,
        ILogger<ArbeitsagenturJobSource> logger)
    {
        _httpClient = httpClient;
        _options = options.Value.Arbeitsagentur;
        _throttle = throttle;
        _logger = logger;
    }

    public string Name => "Arbeitsagentur";

    /// <summary>Germany only. Claiming Europe/EMEA/GCC coverage here would be dishonest.</summary>
    public bool Supports(GeoTarget geo) =>
        geo.Scope == RemoteScope.Country &&
        (string.Equals(geo.Country, "Germany", StringComparison.OrdinalIgnoreCase) ||
         string.Equals(geo.Country, "Deutschland", StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Several English terms collapse to the same German search phrase, so identical keys let the
    /// discovery run reuse one upstream call instead of repeating it.
    /// </summary>
    public string BuildRequestKey(JobQuery query) =>
        BuildSearchUrl(GermanTermMapper.ToGermanQuery(query.Term), query.Geo, query.MaxResults);

    public async Task<SourceQueryResult> ExecuteQueryAsync(
        JobQuery query,
        CancellationToken cancellationToken = default)
    {
        var apiCalls = 0;
        var searchTerms = BuildSearchTerms(query);
        var url = string.Empty;
        List<Stellenangebot> hits = [];

        foreach (var term in searchTerms)
        {
            url = BuildSearchUrl(term, query.Geo, query.MaxResults);
            try
            {
                await _throttle.WaitAsync(Name, Interval, cancellationToken);
                apiCalls++;
                hits = await FetchSearchAsync(url, cancellationToken);
                if (hits.Count > 0)
                    break;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "Arbeitsagentur search failed for '{Term}'", term);
                return new SourceQueryResult([], apiCalls, url, ex.Message);
            }
        }

        if (hits.Count == 0)
            return new SourceQueryResult([], apiCalls, url);

        // Descriptions live behind a detail call. Prioritise postings whose title already shows
        // .NET/C# so the budget is spent where matching can actually succeed.
        var ordered = hits
            .Where(h => !string.IsNullOrWhiteSpace(h.Refnr) && !string.IsNullOrWhiteSpace(h.Titel))
            .OrderByDescending(h => PrimaryStackAnalyzer.HasDotNetPrimaryEvidence(h.Titel!, string.Empty))
            .ThenByDescending(h => h.AktuelleVeroeffentlichungsdatum)
            .Take(query.MaxResults)
            .ToList();

        var detailBudget = Math.Max(0, _options.MaxDetailFetchesPerQuery);
        var results = new List<JobSourceResult>();

        foreach (var hit in ordered)
        {
            cancellationToken.ThrowIfCancellationRequested();
            string? description = null;

            if (detailBudget > 0)
            {
                detailBudget--;
                try
                {
                    await _throttle.WaitAsync(Name, Interval, cancellationToken);
                    apiCalls++;
                    description = await FetchDescriptionAsync(hit.Refnr!, cancellationToken);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    _logger.LogDebug(ex, "Arbeitsagentur detail fetch failed for {Refnr}", hit.Refnr);
                }
            }

            results.Add(Map(hit, description));
        }

        _logger.LogInformation(
            "Arbeitsagentur query completed Term='{Term}' Geo={Geo} Jobs={Count} ApiCalls={Calls}",
            query.Term, query.Geo.Label, results.Count, apiCalls);

        return new SourceQueryResult(results, apiCalls, url);
    }

    private IEnumerable<string> BuildSearchTerms(JobQuery query)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var term in query.AllTerms())
        {
            var german = GermanTermMapper.ToGermanQuery(term);
            if (seen.Add(german))
                yield return german;
        }
    }

    private TimeSpan Interval => TimeSpan.FromMilliseconds(Math.Max(0, _options.MinIntervalMs));

    private string BuildSearchUrl(string term, GeoTarget geo, int maxResults)
    {
        var parts = new List<string>
        {
            $"was={Uri.EscapeDataString(term)}",
            $"size={Math.Clamp(maxResults, 1, 100)}",
            "page=1"
        };

        if (!string.IsNullOrWhiteSpace(geo.City))
        {
            parts.Add($"wo={Uri.EscapeDataString(geo.City)}");
            parts.Add($"umkreis={Math.Clamp(_options.RadiusKm, 0, 200)}");
        }

        return $"{_options.BaseUrl.TrimEnd('/')}/pc/v4/jobs?{string.Join("&", parts)}";
    }

    private async Task<List<Stellenangebot>> FetchSearchAsync(string url, CancellationToken cancellationToken)
    {
        using var request = CreateRequest(HttpMethod.Get, url);
        using var response = await _httpClient.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        var payload = await JsonSerializer.DeserializeAsync<JobsucheResponse>(stream, SerializerOptions, cancellationToken)
            ?? new JobsucheResponse();
        return payload.Stellenangebote;
    }

    private async Task<string?> FetchDescriptionAsync(string refnr, CancellationToken cancellationToken)
    {
        var encoded = Convert.ToBase64String(Encoding.UTF8.GetBytes(refnr));
        var url = $"{_options.BaseUrl.TrimEnd('/')}/pc/v4/jobdetails/{Uri.EscapeDataString(encoded)}";

        using var request = CreateRequest(HttpMethod.Get, url);
        using var response = await _httpClient.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
            return null;

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        var detail = await JsonSerializer.DeserializeAsync<JobDetail>(stream, SerializerOptions, cancellationToken);
        return detail?.StellenangebotsBeschreibung;
    }

    private HttpRequestMessage CreateRequest(HttpMethod method, string url)
    {
        var request = new HttpRequestMessage(method, url);
        request.Headers.TryAddWithoutValidation("X-API-Key", _options.ApiKey);
        return request;
    }

    private static JobSourceResult Map(Stellenangebot hit, string? description)
    {
        var city = hit.Arbeitsort?.Ort?.Trim();
        var region = hit.Arbeitsort?.Region?.Trim();
        var locationParts = new[] { city, region, "Germany" }
            .Where(p => !string.IsNullOrWhiteSpace(p))
            .ToList();

        var body = string.IsNullOrWhiteSpace(description)
            ? $"{hit.Beruf} {hit.Titel}".Trim()
            : description;

        return new JobSourceResult
        {
            ExternalId = hit.Refnr!,
            Source = "Arbeitsagentur",
            Title = hit.Titel!.Trim(),
            Company = string.IsNullOrWhiteSpace(hit.Arbeitgeber) ? "Unknown" : hit.Arbeitgeber.Trim(),
            Location = string.Join(", ", locationParts),
            WorkMode = JobNormalizer.ParseWorkMode($"{string.Join(" ", locationParts)} {body}"),
            Description = JobNormalizer.NormalizeText(body),
            ApplicationUrl = $"https://www.arbeitsagentur.de/jobsuche/jobdetail/{Uri.EscapeDataString(hit.Refnr!)}",
            PostedAt = ParseDate(hit.AktuelleVeroeffentlichungsdatum)
        };
    }

    private static DateTime? ParseDate(string? value) =>
        DateTime.TryParse(value, out var dt) ? DateTime.SpecifyKind(dt, DateTimeKind.Utc) : null;

    private static readonly JsonSerializerOptions SerializerOptions = new() { PropertyNameCaseInsensitive = true };

    private sealed class JobsucheResponse
    {
        [JsonPropertyName("stellenangebote")] public List<Stellenangebot> Stellenangebote { get; set; } = [];
        [JsonPropertyName("maxErgebnisse")] public int MaxErgebnisse { get; set; }
    }

    private sealed class Stellenangebot
    {
        [JsonPropertyName("beruf")] public string? Beruf { get; set; }
        [JsonPropertyName("titel")] public string? Titel { get; set; }
        [JsonPropertyName("refnr")] public string? Refnr { get; set; }
        [JsonPropertyName("arbeitgeber")] public string? Arbeitgeber { get; set; }
        [JsonPropertyName("arbeitsort")] public Arbeitsort? Arbeitsort { get; set; }

        [JsonPropertyName("aktuelleVeroeffentlichungsdatum")]
        public string? AktuelleVeroeffentlichungsdatum { get; set; }
    }

    private sealed class Arbeitsort
    {
        [JsonPropertyName("ort")] public string? Ort { get; set; }
        [JsonPropertyName("region")] public string? Region { get; set; }
        [JsonPropertyName("land")] public string? Land { get; set; }
    }

    private sealed class JobDetail
    {
        [JsonPropertyName("stellenangebotsBeschreibung")] public string? StellenangebotsBeschreibung { get; set; }
        [JsonPropertyName("stellenangebotsTitel")] public string? StellenangebotsTitel { get; set; }
    }
}

/// <summary>
/// Maps canonical English query terms onto the German phrasing the Arbeitsagentur index uses.
/// Collapsing synonyms here is deliberate: it turns ~19 English terms into a handful of upstream calls.
/// </summary>
public static class GermanTermMapper
{
    public static string ToGermanQuery(string term)
    {
        if (string.IsNullOrWhiteSpace(term))
            return term ?? string.Empty;

        var value = term.Trim();

        // Seniority levels without a German equivalent collapse onto "Senior".
        value = Replace(value, "Principal ", "Senior ");
        value = Replace(value, "Staff ", "Senior ");

        value = Replace(value, ".NET Team Lead", ".NET Teamleiter");
        value = Replace(value, "Tech Lead .NET", ".NET Teamleiter");
        value = Replace(value, "Technical Lead .NET", ".NET Teamleiter");
        value = Replace(value, "Engineering Lead .NET", ".NET Teamleiter");
        value = Replace(value, "Software Architect .NET", ".NET Architekt");
        value = Replace(value, "Solution Architect .NET", ".NET Architekt");

        value = Replace(value, "Full Stack", "Fullstack");
        value = Replace(value, "Full-Stack", "Fullstack");

        value = Replace(value, "Architect", "Architekt");
        value = Replace(value, "Developer", "Entwickler");
        value = Replace(value, "Engineer", "Entwickler");

        return CollapseWhitespace(value);
    }

    private static string Replace(string input, string search, string replacement)
    {
        var index = input.IndexOf(search, StringComparison.OrdinalIgnoreCase);
        return index < 0
            ? input
            : input[..index] + replacement + input[(index + search.Length)..];
    }

    private static string CollapseWhitespace(string value) =>
        string.Join(' ', value.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
}
