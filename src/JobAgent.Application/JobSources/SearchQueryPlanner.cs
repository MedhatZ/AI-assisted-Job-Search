using JobAgent.Application.Phase5;
using JobAgent.Domain.Entities;

namespace JobAgent.Application.JobSources;

public sealed record SearchQueryPlan(
    IReadOnlyList<JobQuery> Queries,
    IReadOnlyList<string> RejectedTerms,
    IReadOnlyList<GeoTarget> GeoTargets);

public interface ISearchQueryPlanner
{
    /// <summary>
    /// Builds the focused query matrix (term x geography) for searchable sources.
    /// Broad standalone terms are never emitted; every query must carry primary-stack evidence.
    /// </summary>
    SearchQueryPlan Plan(
        CandidateProfile candidate,
        IReadOnlyList<JobSearchProfile> searchProfiles,
        Guid? onlySearchProfileId = null,
        int maxQueries = 400,
        int maxResultsPerQuery = 25);
}

public sealed class SearchQueryPlanner : ISearchQueryPlanner
{
    /// <summary>Primary-stack tokens; a query term must contain at least one of these.</summary>
    public static readonly string[] StackTokens =
    [
        ".net", "asp.net", "dotnet", "c#", "csharp", "entity framework", "ef core", "blazor"
    ];

    /// <summary>
    /// Terms that must never be searched on their own — they return arbitrary engineering roles.
    /// </summary>
    public static readonly string[] BroadTerms =
    [
        "software engineer", "software developer", "developer", "engineer",
        "backend engineer", "backend developer", "back end developer",
        "frontend engineer", "full stack developer", "full stack engineer",
        "staff engineer", "principal engineer", "architect", "software architect",
        "solution architect", "solutions architect", "tech lead", "technical lead",
        "team lead", "engineering lead", "product engineer", "programmer"
    ];

    /// <summary>Canonical V2.1 validation families.</summary>
    public static readonly (string Family, string[] Terms)[] CanonicalFamilies =
    [
        ("Senior .NET",
        [
            "Senior .NET Developer", "Senior .NET Engineer", "Senior C# Developer", "Senior C# Engineer"
        ]),
        ("Lead .NET",
        [
            "Lead .NET Developer", "Lead .NET Engineer", ".NET Team Lead", "Tech Lead .NET"
        ]),
        ("Backend .NET",
        [
            "Backend .NET Developer", "Backend .NET Engineer", "ASP.NET Core Developer"
        ]),
        ("Full Stack .NET",
        [
            "Senior Full Stack .NET Developer", "Senior Full Stack .NET Engineer",
            ".NET React Developer", ".NET Angular Developer"
        ]),
        ("Architect/Principal .NET",
        [
            ".NET Architect", "Software Architect .NET", "Principal .NET Engineer", "Staff .NET Engineer"
        ])
    ];

    public SearchQueryPlan Plan(
        CandidateProfile candidate,
        IReadOnlyList<JobSearchProfile> searchProfiles,
        Guid? onlySearchProfileId = null,
        int maxQueries = 400,
        int maxResultsPerQuery = 25)
    {
        var geoTargets = ResolveGeoTargets(candidate);
        var rejected = new List<string>();
        var terms = new List<PlannedTerm>();
        var seenTerms = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var profiles = onlySearchProfileId is Guid id
            ? searchProfiles.Where(p => p.Id == id).ToList()
            : searchProfiles.ToList();

        // Search profiles drive discovery: their stack-qualified titles come first.
        foreach (var profile in profiles.OrderByDescending(p => p.Priority).ThenBy(p => p.Name))
        {
            var excluded = JsonList.Parse(profile.ExcludedKeywordsJson);
            foreach (var title in JsonList.Parse(profile.TitlesJson))
            {
                var term = Normalize(title);
                if (term.Length == 0)
                    continue;

                if (!IsStackQualified(term))
                {
                    rejected.Add($"{term} (broad term without .NET/C# evidence, profile '{profile.Name}')");
                    continue;
                }

                if (!seenTerms.Add(term))
                    continue;

                terms.Add(new PlannedTerm(profile.Name, term, profile.Id, profile.Name, excluded));
            }
        }

        // Canonical families guarantee coverage even when profile titles are all broad.
        var canonicalExclusions = profiles.SelectMany(p => JsonList.Parse(p.ExcludedKeywordsJson))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        foreach (var (family, familyTerms) in CanonicalFamilies)
        {
            foreach (var raw in familyTerms)
            {
                var term = Normalize(raw);
                if (!IsStackQualified(term))
                {
                    rejected.Add($"{term} (broad term without .NET/C# evidence)");
                    continue;
                }

                if (!seenTerms.Add(term))
                    continue;

                terms.Add(new PlannedTerm(family, term, null, null, canonicalExclusions));
            }
        }

        // Term-major so that hitting the cap trims the least important families rather than
        // silently dropping an entire geography.
        var queries = new List<JobQuery>();
        foreach (var term in terms)
        {
            foreach (var geo in geoTargets)
            {
                if (queries.Count >= maxQueries)
                    break;

                queries.Add(new JobQuery
                {
                    Family = term.Family,
                    Term = term.Term,
                    Geo = geo,
                    TermVariants = BuildVariants(term.Term),
                    StackTokens = StackTokens.Where(t => term.Term.Contains(t, StringComparison.OrdinalIgnoreCase)).ToList(),
                    SearchProfileId = term.SearchProfileId,
                    ProfileName = term.ProfileName,
                    MaxResults = maxResultsPerQuery,
                    ExcludedKeywords = term.ExcludedKeywords
                });
            }
        }

        return new SearchQueryPlan(queries, rejected, geoTargets);
    }

    public static bool IsStackQualified(string term)
    {
        if (string.IsNullOrWhiteSpace(term))
            return false;

        var lower = term.ToLowerInvariant();

        // A bare broad term never qualifies, even if the stack token list ever widens.
        if (BroadTerms.Any(b => string.Equals(lower, b, StringComparison.Ordinal)))
            return false;

        return StackTokens.Any(t => lower.Contains(t, StringComparison.Ordinal));
    }

    /// <summary>
    /// Alternative spellings for sources that index ".NET", "dotnet" and "C#" differently.
    /// </summary>
    public static IReadOnlyList<string> BuildVariants(string term)
    {
        var variants = new List<string>();

        void Add(string candidate)
        {
            if (!string.IsNullOrWhiteSpace(candidate) &&
                !string.Equals(candidate, term, StringComparison.OrdinalIgnoreCase) &&
                !variants.Contains(candidate, StringComparer.OrdinalIgnoreCase))
            {
                variants.Add(candidate);
            }
        }

        if (term.Contains("ASP.NET", StringComparison.OrdinalIgnoreCase))
        {
            Add(ReplaceIgnoreCase(term, "ASP.NET", "ASPNET"));
            Add(ReplaceIgnoreCase(term, "ASP.NET", ".NET"));
        }
        else if (term.Contains(".NET", StringComparison.OrdinalIgnoreCase))
        {
            Add(ReplaceIgnoreCase(term, ".NET", "dotnet"));
        }

        if (term.Contains("C#", StringComparison.OrdinalIgnoreCase))
        {
            Add(ReplaceIgnoreCase(term, "C#", "CSharp"));
            Add(ReplaceIgnoreCase(term, "C#", ".NET"));
        }

        return variants;
    }

    public static IReadOnlyList<GeoTarget> ResolveGeoTargets(CandidateProfile candidate)
    {
        var targets = new List<GeoTarget>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void Add(GeoTarget target)
        {
            if (seen.Add(target.Label))
                targets.Add(target);
        }

        foreach (var preference in candidate.PreferredLocations)
        {
            var p = preference.Trim().ToLowerInvariant();
            if (p.Length == 0)
                continue;

            switch (p)
            {
                case "remote" or "worldwide" or "anywhere" or "global":
                    Add(GeoTarget.Worldwide);
                    break;
                case "europe" or "eu":
                    Add(GeoTarget.Europe);
                    break;
                case "emea":
                    Add(GeoTarget.Emea);
                    break;
                case "germany" or "deutschland":
                    Add(GeoTarget.ForCountry("Germany"));
                    break;
                case "berlin" or "munich" or "münchen" or "frankfurt" or "hamburg" or "cologne":
                    Add(GeoTarget.ForCountry("Germany", Capitalize(p)));
                    break;
                case "uae" or "united arab emirates":
                    Add(GeoTarget.ForGcc("United Arab Emirates"));
                    break;
                case "dubai" or "abu dhabi":
                    Add(GeoTarget.ForGcc("United Arab Emirates", Capitalize(p)));
                    break;
                case "saudi arabia" or "ksa":
                    Add(GeoTarget.ForGcc("Saudi Arabia"));
                    break;
                case "riyadh" or "jeddah":
                    Add(GeoTarget.ForGcc("Saudi Arabia", Capitalize(p)));
                    break;
                case "qatar":
                    Add(GeoTarget.ForGcc("Qatar"));
                    break;
                case "doha":
                    Add(GeoTarget.ForGcc("Qatar", "Doha"));
                    break;
                case "kuwait":
                    Add(GeoTarget.ForGcc("Kuwait"));
                    break;
                case "bahrain":
                    Add(GeoTarget.ForGcc("Bahrain"));
                    break;
                case "oman":
                    Add(GeoTarget.ForGcc("Oman"));
                    break;
                case "egypt" or "cairo":
                    Add(GeoTarget.ForCountry("Egypt"));
                    break;
                default:
                    Add(GeoTarget.ForCountry(Capitalize(p)));
                    break;
            }
        }

        if (targets.Count == 0)
            Add(GeoTarget.Worldwide);

        // EMEA is a genuine upstream scope on remote boards and covers a Europe + Gulf candidate.
        if (targets.Any(t => t.Scope is RemoteScope.Europe) && targets.All(t => t.Scope != RemoteScope.Emea))
            Add(GeoTarget.Emea);

        // A country-wide search already covers its cities, so city targets would only duplicate calls.
        var countries = targets
            .Where(t => t.City is null && t.Country is not null)
            .Select(t => t.Country!)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        // V2.1 priority: Germany first, then Europe/EMEA, then worldwide, then the rest.
        return targets
            .Where(t => t.City is null || !countries.Contains(t.Country!))
            .OrderBy(t => t.Scope switch
            {
                RemoteScope.Country when t.Country == "Germany" => 0,
                RemoteScope.Europe => 1,
                RemoteScope.Emea => 2,
                RemoteScope.Worldwide => 3,
                RemoteScope.Country => 4,
                RemoteScope.Gcc => 5,
                _ => 6
            })
            .ThenBy(t => t.Label, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static string Normalize(string value) => value.Trim();

    private static string Capitalize(string value) =>
        value.Length == 0 ? value : char.ToUpperInvariant(value[0]) + value[1..];

    private static string ReplaceIgnoreCase(string input, string search, string replacement)
    {
        var index = input.IndexOf(search, StringComparison.OrdinalIgnoreCase);
        return index < 0
            ? input
            : input[..index] + replacement + input[(index + search.Length)..];
    }

    private sealed record PlannedTerm(
        string Family,
        string Term,
        Guid? SearchProfileId,
        string? ProfileName,
        IReadOnlyList<string> ExcludedKeywords);
}
