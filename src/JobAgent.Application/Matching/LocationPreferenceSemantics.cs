namespace JobAgent.Application.Matching;

/// <summary>
/// Shared location preference semantics for matching explanations and AI prompts.
/// </summary>
public static class LocationPreferenceSemantics
{
    private static readonly HashSet<string> GermanCities = new(StringComparer.OrdinalIgnoreCase)
    {
        "berlin", "munich", "münchen", "muenchen", "hamburg", "frankfurt", "cologne", "köln", "koeln",
        "leipzig", "dresden", "stuttgart", "düsseldorf", "duesseldorf", "dortmund", "essen", "bremen",
        "nürnberg", "nuernberg", "nuremberg", "hannover", "hanover", "leipzig", "magdeburg", "erfurt",
        "wiesbaden", "mainz", "bonn", "mannheim", "karlsruhe", "augsburg", "freiburg", "kiel", "rostock"
    };

    private static readonly HashSet<string> GermanStates = new(StringComparer.OrdinalIgnoreCase)
    {
        "bayern", "bavaria", "sachsen", "saxony", "hessen", "hesse", "berlin", "hamburg", "bremen",
        "niedersachsen", "lower saxony", "nordrhein-westfalen", "nrw", "baden-württemberg",
        "baden-wuerttemberg", "rheinland-pfalz", "saarland", "schleswig-holstein", "thüringen",
        "thueringen", "mecklenburg", "brandenburg", "sachsen-anhalt"
    };

    public static bool PreferenceCoversLocation(string preference, string jobLocation)
    {
        if (string.IsNullOrWhiteSpace(preference) || string.IsNullOrWhiteSpace(jobLocation))
            return false;

        var pref = preference.Trim().ToLowerInvariant();
        var jobLoc = jobLocation.ToLowerInvariant();

        if (pref is "remote" or "worldwide" or "anywhere" or "global")
            return jobLoc.Contains("remote") || jobLoc is "remote" or "";

        if (pref is "europe" or "emea" or "eu")
            return ContainsEuropeSignal(jobLoc) || IsInGermany(jobLoc);

        if (pref is "germany" or "deutschland")
            return IsInGermany(jobLoc);

        if (GermanCities.Contains(pref) || GermanStates.Contains(pref))
            return jobLoc.Contains(pref) || IsInGermany(jobLoc) && pref == preference.Trim().ToLowerInvariant();

        return jobLoc.Contains(pref) || pref.Contains(jobLoc);
    }

    public static bool IsInGermany(string jobLocationOrBlob)
    {
        var l = jobLocationOrBlob.ToLowerInvariant();
        if (l.Contains("germany") || l.Contains("deutschland") || l.Contains("federal republic of germany"))
            return true;

        if (GermanCities.Any(c => ContainsCityToken(l, c)))
            return true;

        if (GermanStates.Any(s => l.Contains(s, StringComparison.Ordinal)))
            return true;

        return false;
    }

    public static string BuildEligibilityNote(
        IReadOnlyList<string> preferredLocations,
        string? jobLocation,
        bool isEligible)
    {
        var location = string.IsNullOrWhiteSpace(jobLocation) ? "n/a" : jobLocation.Trim();
        if (preferredLocations.Count == 0)
            return $"Location eligibility: Eligible (no preference constraints). Job: {location}";

        var germanyAllowed = preferredLocations.Any(p =>
        {
            var x = p.Trim().ToLowerInvariant();
            return x is "germany" or "deutschland";
        });

        if (isEligible && germanyAllowed && IsInGermany(location))
        {
            return $"Location eligibility: Eligible — Germany preference covers '{location}'. " +
                   "Specific preferred cities (e.g. Berlin) do not exclude other German cities.";
        }

        if (isEligible)
            return $"Location eligibility: Eligible for preferences [{string.Join(", ", preferredLocations)}]. Job: {location}";

        return $"Location eligibility: Not eligible for preferences [{string.Join(", ", preferredLocations)}]. Job: {location}";
    }

    private static bool ContainsCityToken(string haystack, string city)
    {
        var idx = haystack.IndexOf(city, StringComparison.Ordinal);
        while (idx >= 0)
        {
            var beforeOk = idx == 0 || !char.IsLetterOrDigit(haystack[idx - 1]);
            var end = idx + city.Length;
            var afterOk = end >= haystack.Length || !char.IsLetterOrDigit(haystack[end]);
            if (beforeOk && afterOk)
                return true;
            idx = haystack.IndexOf(city, idx + 1, StringComparison.Ordinal);
        }

        return false;
    }

    private static bool ContainsEuropeSignal(string jobLoc) =>
        jobLoc.Contains("europe") || jobLoc.Contains("emea") || jobLoc.Contains("eu ") ||
        IsInGermany(jobLoc) ||
        jobLoc.Contains("uk") || jobLoc.Contains("united kingdom") ||
        jobLoc.Contains("ireland") || jobLoc.Contains("netherlands") || jobLoc.Contains("france") ||
        jobLoc.Contains("spain") || jobLoc.Contains("poland") || jobLoc.Contains("portugal") ||
        jobLoc.Contains("sweden") || jobLoc.Contains("norway") || jobLoc.Contains("denmark") ||
        jobLoc.Contains("switzerland") || jobLoc.Contains("austria") || jobLoc.Contains("belgium") ||
        jobLoc.Contains("italy");
}
