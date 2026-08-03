using JobAgent.Application.Common;

namespace JobAgent.Application.JobSources;

/// <summary>
/// Lightweight pre-ingestion filter for ATS board sources.
/// Board catalog fetches return all jobs (minus explicit exclusions); relevance is decided by matching.
/// </summary>
public static class AtsJobPrefetchFilter
{
    private static readonly string[] NonEngineeringTitleSignals =
    [
        "sales", "marketing", "recruiter", "account executive", "customer success",
        "legal counsel", "paralegal", "finance", "accountant", "hr ", "human resources",
        "product designer", "graphic designer", "copywriter", "office manager"
    ];

    public static bool ShouldInclude(JobSourceResult job, JobSearchCriteria criteria)
    {
        var blob = $"{job.Title} {job.Description}".ToLowerInvariant();

        if (criteria.ExcludedKeywords.Count > 0 &&
            KeywordMatcher.ContainsAnyKeyword(blob, criteria.ExcludedKeywords))
        {
            return false;
        }

        if (criteria.PrefetchFullBoard || criteria.SearchProfileId is not null)
        {
            // Drop obvious non-engineering postings early; keep backend/full-stack/software roles for matching.
            var title = job.Title.ToLowerInvariant();
            if (NonEngineeringTitleSignals.Any(s => title.Contains(s, StringComparison.Ordinal)))
                return false;

            return true;
        }

        return MatchesLegacyKeywords(job, criteria);
    }

    private static bool MatchesLegacyKeywords(JobSourceResult job, JobSearchCriteria criteria)
    {
        if (string.IsNullOrWhiteSpace(criteria.Keywords) && criteria.RequiredSkills.Count == 0)
            return true;

        var blob = $"{job.Title} {job.Description}".ToLowerInvariant();
        if (!string.IsNullOrWhiteSpace(criteria.Keywords) &&
            !criteria.Keywords.Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Any(k => blob.Contains(k.ToLowerInvariant())))
        {
            return false;
        }

        if (criteria.RequiredSkills.Count == 0)
            return true;

        // At least one required skill (not all) for legacy keyword mode.
        return criteria.RequiredSkills.Any(s =>
            !string.IsNullOrWhiteSpace(s) && blob.Contains(s.Trim().ToLowerInvariant()));
    }
}
