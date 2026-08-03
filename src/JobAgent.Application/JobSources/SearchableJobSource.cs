namespace JobAgent.Application.JobSources;

/// <summary>
/// Geographic eligibility scope for a discovery query. Remote is never assumed to be global.
/// </summary>
public enum RemoteScope
{
    Unknown = 0,
    Worldwide = 1,
    Europe = 2,
    Emea = 3,
    Gcc = 4,
    Country = 5
}

/// <summary>A geography a query is executed against, derived from candidate preferences.</summary>
public sealed record GeoTarget(string Label, RemoteScope Scope, string? Country = null, string? City = null)
{
    public static readonly GeoTarget Worldwide = new("Remote worldwide", RemoteScope.Worldwide);
    public static readonly GeoTarget Europe = new("Remote Europe", RemoteScope.Europe);
    public static readonly GeoTarget Emea = new("Remote EMEA", RemoteScope.Emea);

    public static GeoTarget ForCountry(string country, string? city = null) =>
        new(city is null ? country : $"{city}, {country}", RemoteScope.Country, country, city);

    public static GeoTarget ForGcc(string country, string? city = null) =>
        new(city is null ? country : $"{city}, {country}", RemoteScope.Gcc, country, city);
}

/// <summary>A single focused discovery query: one search term against one geography.</summary>
public sealed record JobQuery
{
    /// <summary>Family the term belongs to, e.g. "Senior .NET" — used for the per-profile funnel.</summary>
    public required string Family { get; init; }

    /// <summary>Canonical term, e.g. "Senior .NET Developer".</summary>
    public required string Term { get; init; }

    public required GeoTarget Geo { get; init; }

    /// <summary>
    /// Alternative upstream spellings, most specific first. Sources that behave differently for
    /// ".NET" / "dotnet" / "C#" can fall back through these.
    /// </summary>
    public IReadOnlyList<string> TermVariants { get; init; } = [];

    /// <summary>Stack tokens the term carries (".net", "c#", "asp.net"). Never empty for a valid query.</summary>
    public IReadOnlyList<string> StackTokens { get; init; } = [];

    public Guid? SearchProfileId { get; init; }
    public string? ProfileName { get; init; }
    public int MaxResults { get; init; } = 25;
    public IReadOnlyList<string> ExcludedKeywords { get; init; } = [];

    public string Key => $"{Family}|{Term}|{Geo.Label}";

    public IEnumerable<string> AllTerms()
    {
        yield return Term;
        foreach (var variant in TermVariants)
        {
            if (!string.Equals(variant, Term, StringComparison.OrdinalIgnoreCase))
                yield return variant;
        }
    }
}

public sealed record SourceQueryResult(
    IReadOnlyCollection<JobSourceResult> Results,
    int ApiCalls,
    string RequestDescription,
    string? ErrorMessage = null)
{
    public static SourceQueryResult Empty(string requestDescription, string? errorMessage = null) =>
        new([], 0, requestDescription, errorMessage);
}

/// <summary>
/// A source that can be queried upstream by keyword and geography. Deliberately not an
/// <see cref="IJobSource"/>: searchable sources are driven by <see cref="JobQuery"/>, never by a
/// board catalog download.
/// </summary>
public interface ISearchableJobSource
{
    string Name { get; }

    /// <summary>False when the source genuinely cannot cover the geography (do not fake coverage).</summary>
    bool Supports(GeoTarget geo);

    /// <summary>Identical keys mean an identical upstream request, so the call can be reused within a run.</summary>
    string BuildRequestKey(JobQuery query);

    Task<SourceQueryResult> ExecuteQueryAsync(JobQuery query, CancellationToken cancellationToken = default);
}

/// <summary>
/// A company/board scoped ATS source (Greenhouse, Lever, Ashby). These cannot be searched by
/// keyword, so they are only used for Target Companies and explicitly curated boards.
/// </summary>
public interface IBoardJobSource : IJobSource
{
}

/// <summary>Reports how many upstream HTTP calls the last operation made, for run observability.</summary>
public interface IApiCallReporter
{
    int LastApiCalls { get; }
}
