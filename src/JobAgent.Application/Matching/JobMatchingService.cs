using JobAgent.Domain.Entities;
using JobAgent.Domain.Enums;
using JobAgent.Application.Options;
using Microsoft.Extensions.Options;

namespace JobAgent.Application.Matching;

public sealed class JobMatchingService : IJobMatchingService
{
    private MatchingOptions _options;
    private readonly IMatchingConfigurationProvider? _configurationProvider;

    private static readonly string[] SeniorKeywords =
    [
        "senior", "lead", "principal", "staff", "architect", "staff engineer"
    ];

    private static readonly string[] MidKeywords =
    [
        "mid", "mid-level", "intermediate", "software engineer", "software developer", "full stack", "fullstack"
    ];

    private static readonly string[] JuniorKeywords =
    [
        "junior", "entry", "graduate", "intern", "associate"
    ];

    public JobMatchingService(IOptions<MatchingOptions> options)
    {
        _options = options.Value;
    }
    public JobMatchingService(IOptions<MatchingOptions> options, IMatchingConfigurationProvider configurationProvider)
    {
        _options = options.Value;
        _configurationProvider = configurationProvider;
    }

    public async Task<JobMatchResult> EvaluateAsync(
        CandidateProfile profile,
        Job job,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (_configurationProvider is not null)
            _options = await _configurationProvider.GetActiveAsync(cancellationToken);

        var jobText = $"{job.Title}\n{job.Description}";
        var candidateSkills = profile.Skills
            .Where(s => s.Skill is not null)
            .ToList();

        var block = EvaluateHardBlockers(profile, job);
        if (block is not null)
        {
            return new JobMatchResult
            {
                Score = 0,
                Decision = MatchDecision.Skip,
                Explanation = block,
                MatchingSkills = [],
                MissingSkills = [],
                IsBlocked = true,
                BlockReason = block
            };
        }

        var matchingSkills = new List<string>();
        var unmatchedCore = new List<string>();
        var unmatchedAdditional = new List<string>();

        var coreSkills = candidateSkills.Where(s => s.IsCore).ToList();
        var additionalSkills = candidateSkills.Where(s => !s.IsCore).ToList();
        var primaryCore = coreSkills.Where(s => PrimaryStackAnalyzer.IsPrimaryStackSkill(s.Skill.Name)).ToList();
        var transferableCore = coreSkills.Where(s => !PrimaryStackAnalyzer.IsPrimaryStackSkill(s.Skill.Name)).ToList();
        var candidateSkillNames = candidateSkills.Select(s => s.Skill.Name).ToList();

        foreach (var skill in coreSkills)
        {
            if (TechnologyNormalizer.TextContainsSkill(jobText, skill.Skill.Name))
            {
                matchingSkills.Add(skill.Skill.Name);
            }
            else
            {
                unmatchedCore.Add(skill.Skill.Name);
            }
        }

        foreach (var skill in additionalSkills)
        {
            if (TechnologyNormalizer.TextContainsSkill(jobText, skill.Skill.Name))
            {
                matchingSkills.Add(skill.Skill.Name);
            }
            else
            {
                unmatchedAdditional.Add(skill.Skill.Name);
            }
        }

        // Keep unmatched* for scoring only — they are NOT "missing skills".
        _ = unmatchedCore;
        _ = unmatchedAdditional;

        // Primary stack skills dominate core score; transferable cores (React/REST) cannot carry alone.
        double coreScore;
        if (coreSkills.Count == 0)
        {
            coreScore = 30;
        }
        else if (primaryCore.Count > 0)
        {
            var primaryMatched = primaryCore.Count(s =>
                matchingSkills.Any(m => TechnologyNormalizer.AreEquivalent(s.Skill.Name, m)));
            var transferableMatched = transferableCore.Count(s =>
                matchingSkills.Any(m => TechnologyNormalizer.AreEquivalent(s.Skill.Name, m)));
            var primaryRatio = (double)primaryMatched / primaryCore.Count;
            var transferableRatio = transferableCore.Count == 0
                ? 0
                : (double)transferableMatched / transferableCore.Count;
            coreScore = primaryRatio * 85 + transferableRatio * 15;
            if (primaryMatched == 0)
            {
                // No C#/.NET/ASP.NET/EF/SQL Server hit → hard-cap core contribution.
                coreScore = Math.Min(coreScore, 18);
            }
        }
        else
        {
            coreScore = (double)matchingSkills.Count(m => coreSkills.Any(c => TechnologyNormalizer.AreEquivalent(c.Skill.Name, m)))
                        / coreSkills.Count * 100;
        }

        var additionalMatched = additionalSkills.Count(s =>
            matchingSkills.Any(m => TechnologyNormalizer.AreEquivalent(s.Skill.Name, m)));
        var additionalScore = additionalSkills.Count == 0
            ? 40
            : Math.Min(100, 40 + additionalMatched * 12);
        var hasPrimaryHit = primaryCore.Count == 0 || primaryCore.Any(s =>
            matchingSkills.Any(m => TechnologyNormalizer.AreEquivalent(s.Skill.Name, m))) ||
            PrimaryStackAnalyzer.HasDotNetPrimaryEvidence(job.Title, job.Description);
        if (!hasPrimaryHit)
        {
            // Transferable skills (React/AWS/Docker) must not inflate wrong-stack jobs.
            additionalScore = Math.Min(additionalScore, 35);
        }

        var experienceScore = ScoreExperience(profile, job);
        var titleScore = ScoreTitle(profile, job);
        var locationScore = ScoreLocationAndWorkMode(profile, job);
        var salaryScore = ScoreSalary(profile, job);
        var domainScore = ScoreDomain(job.Title, jobText);
        var stackAdjustment = ScoreStackAlignment(job.Title, jobText);

        var weighted =
            coreScore * _options.CoreSkillsWeight +
            experienceScore * _options.ExperienceWeight +
            titleScore * _options.TitleWeight +
            additionalScore * _options.AdditionalSkillsWeight +
            locationScore * _options.LocationWorkModeWeight +
            salaryScore * _options.SalaryWeight +
            domainScore * _options.DomainWeight;

        var score = (int)Math.Clamp(Math.Round(weighted) + stackAdjustment, 0, 100);
        var decision = ToDecision(score);

        // Missing skills = job requirements the candidate lacks (NOT candidate skills absent from the JD).
        var jobRequirements = JobRequirementExtractor.ExtractRequiredTechnologies(job.Title, job.Description);
        var missing = JobRequirementExtractor.FindMissingSkills(jobRequirements, candidateSkillNames);
        var unknown = JobRequirementExtractor.DetectUnknownRequirements(job.Title, job.Description);
        var salaryDisclosed = job.SalaryMin is > 0 || job.SalaryMax is > 0;
        var risks = JobRequirementExtractor.DetectRisks(
            new JobRequirementExtractor.CandidateProfileYears(profile.YearsOfExperience),
            job.Title,
            job.Description,
            salaryDisclosed);
        var locationEligible = PrimaryStackAnalyzer.IsLocationEligible(profile, job);
        var locationNote = LocationPreferenceSemantics.BuildEligibilityNote(
            profile.PreferredLocations, job.Location, locationEligible);

        var explanation = BuildExplanation(
            score, decision, matchingSkills, missing, unknown, risks, locationNote,
            coreScore, experienceScore, titleScore);

        return new JobMatchResult
        {
            Score = score,
            Decision = decision,
            Explanation = explanation,
            MatchingSkills = matchingSkills.Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
            MissingSkills = missing,
            UnknownRequirements = unknown,
            Risks = risks,
            LocationFitNote = locationNote,
            CandidateSkillNames = candidateSkillNames,
            IsBlocked = false
        };
    }

    private string? EvaluateHardBlockers(CandidateProfile profile, Job job)
    {
        if (profile.MinimumSalary is > 0 &&
            job.SalaryMax is > 0 &&
            job.SalaryMax < profile.MinimumSalary)
        {
            return $"Hard blocker: job salary max ({job.SalaryMax:0} {job.Currency}) is below minimum ({profile.MinimumSalary:0} {profile.Currency}).";
        }

        if (profile.PreferredWorkMode != WorkMode.Unknown &&
            job.WorkMode != WorkMode.Unknown &&
            !IsWorkModeCompatible(profile.PreferredWorkMode, job.WorkMode))
        {
            return $"Hard blocker: preferred work mode {profile.PreferredWorkMode} conflicts with job work mode {job.WorkMode}.";
        }

        var locationReason = PrimaryStackAnalyzer.LocationBlockReason(profile, job);
        if (locationReason is not null)
        {
            return $"Hard blocker: {locationReason}";
        }

        var altStack = PrimaryStackAnalyzer.DetectExclusiveAltStack(job.Title, job.Description);
        if (altStack is not null)
        {
            return $"Hard blocker: exclusive {altStack} stack without .NET/C#.";
        }

        var roleFamily = PrimaryStackAnalyzer.DetectIrrelevantRoleFamily(job.Title, job.Description);
        if (roleFamily is not null)
        {
            return $"Hard blocker: {roleFamily} role is outside candidate target.";
        }

        return null;
    }

    private static bool IsLocationCompatible(IReadOnlyList<string> preferred, string jobLocation)
    {
        var jobLoc = jobLocation.ToLowerInvariant();
        foreach (var loc in preferred)
        {
            var preference = loc.Trim().ToLowerInvariant();
            if (string.IsNullOrEmpty(preference))
            {
                continue;
            }

            if (preference is "remote" or "worldwide" or "anywhere" or "global")
            {
                return true;
            }

            if (preference is "europe" or "emea" or "eu")
            {
                if (ContainsEuropeSignal(jobLoc))
                    return true;
            }

            if (preference is "germany" or "deutschland")
            {
                if (LocationPreferenceSemantics.IsInGermany(jobLoc))
                    return true;
            }

            if (preference is "uae" or "united arab emirates" or "dubai" or "abu dhabi")
            {
                if (jobLoc.Contains("uae") || jobLoc.Contains("dubai") || jobLoc.Contains("abu dhabi") ||
                    jobLoc.Contains("united arab emirates"))
                    return true;
            }

            if (preference is "saudi arabia" or "ksa" or "riyadh")
            {
                if (jobLoc.Contains("saudi") || jobLoc.Contains("riyadh") || jobLoc.Contains("ksa"))
                    return true;
            }

            if (preference is "qatar" or "doha")
            {
                if (jobLoc.Contains("qatar") || jobLoc.Contains("doha"))
                    return true;
            }

            if (preference is "kuwait")
            {
                if (jobLoc.Contains("kuwait"))
                    return true;
            }

            if (preference is "bahrain" or "manama")
            {
                if (jobLoc.Contains("bahrain") || jobLoc.Contains("manama"))
                    return true;
            }

            if (preference is "oman" or "muscat")
            {
                if (jobLoc.Contains("oman") || jobLoc.Contains("muscat"))
                    return true;
            }

            if (jobLoc.Contains(preference) || preference.Contains(jobLoc))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsWorkModeCompatible(WorkMode preferred, WorkMode job)
    {
        if (preferred == job)
        {
            return true;
        }

        // Hybrid preference can accept remote; remote-only candidates reject on-site.
        return preferred switch
        {
            WorkMode.Hybrid => job is WorkMode.Hybrid or WorkMode.Remote,
            WorkMode.Remote => job == WorkMode.Remote,
            WorkMode.OnSite => job is WorkMode.OnSite or WorkMode.Hybrid,
            _ => true
        };
    }

    private static double ScoreExperience(CandidateProfile profile, Job job)
    {
        var text = $"{job.Title} {job.Description}".ToLowerInvariant();
        var years = (double)profile.YearsOfExperience;

        if (SeniorKeywords.Any(k => text.Contains(k)))
        {
            if (years >= 7) return 100;
            if (years >= 5) return 80;
            if (years >= 3) return 50;
            return 20;
        }

        if (JuniorKeywords.Any(k => text.Contains(k)))
        {
            if (years <= 3) return 100;
            if (years <= 5) return 70;
            return 40;
        }

        if (MidKeywords.Any(k => text.Contains(k)))
        {
            if (years is >= 3 and <= 8) return 100;
            if (years is >= 2 and < 3) return 70;
            if (years > 8) return 85;
            return 40;
        }

        // Unknown seniority: score by general experience presence.
        return years switch
        {
            >= 5 => 90,
            >= 3 => 75,
            >= 1 => 60,
            _ => 40
        };
    }

    private static double ScoreTitle(CandidateProfile profile, Job job)
    {
        var candidateTitle = profile.CurrentTitle.ToLowerInvariant();
        var jobTitle = job.Title.ToLowerInvariant();

        var candidateTokens = TokenizeTitle(candidateTitle);
        var jobTokens = TokenizeTitle(jobTitle);

        if (candidateTokens.Count == 0 || jobTokens.Count == 0)
        {
            return 50;
        }

        if (jobTitle.Contains(candidateTitle, StringComparison.OrdinalIgnoreCase) ||
            candidateTitle.Contains(jobTitle, StringComparison.OrdinalIgnoreCase))
        {
            return 100;
        }

        // Treat .NET / ASP.NET / C# family titles as closely related.
        var family = new[] { "net", "dotnet", "aspnet", "asp", "csharp", "c#", "backend", "full", "stack", "developer", "engineer", "software" };
        var familyHits = family.Count(token =>
            candidateTitle.Contains(token, StringComparison.OrdinalIgnoreCase) &&
            jobTitle.Contains(token, StringComparison.OrdinalIgnoreCase));

        var overlap = candidateTokens.Intersect(jobTokens, StringComparer.OrdinalIgnoreCase).Count();
        var ratio = (double)overlap / Math.Max(candidateTokens.Count, 1);
        var familyBonus = Math.Min(40, familyHits * 12);

        return Math.Clamp(ratio * 100 + familyBonus, 20, 100);
    }

    private static HashSet<string> TokenizeTitle(string title)
    {
        var stop = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "a", "an", "the", "and", "or", "of", "in", "for", "to", "with"
        };

        return title
            .Split([' ', '/', '-', ',', '|', '(', ')'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(t => t.Length > 1 && !stop.Contains(t))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    private static double ScoreLocationAndWorkMode(CandidateProfile profile, Job job)
    {
        double workModeScore = job.WorkMode switch
        {
            WorkMode.Unknown => 70,
            _ when job.WorkMode == profile.PreferredWorkMode => 100,
            _ when IsWorkModeCompatible(profile.PreferredWorkMode, job.WorkMode) => 80,
            _ => 40
        };

        double locationScore;
        if (!PrimaryStackAnalyzer.IsLocationEligible(profile, job))
        {
            locationScore = 10;
        }
        else if (job.WorkMode == WorkMode.Remote &&
                 PrimaryStackAnalyzer.IsGeoRestricted(job.Location, job.Description, job.WorkMode))
        {
            // Eligible geo-restricted remote (matched preferred region) — good but not automatic 100.
            locationScore = 85;
        }
        else if (job.WorkMode == WorkMode.Remote)
        {
            locationScore = 95;
        }
        else if (profile.PreferredLocations.Count > 0 && !string.IsNullOrWhiteSpace(job.Location))
        {
            locationScore = profile.PreferredLocations.Any(loc =>
                    LocationPreferenceSemantics.PreferenceCoversLocation(loc, job.Location!) ||
                    LocationMatchesPreference(loc, job.Location!))
                ? 100
                : 30;
        }
        else
        {
            locationScore = 70;
        }

        return (workModeScore + locationScore) / 2.0;
    }

    private static double ScoreSalary(CandidateProfile profile, Job job)
    {
        if (profile.MinimumSalary is null or <= 0)
        {
            return 70;
        }

        if (job.SalaryMin is null && job.SalaryMax is null)
        {
            return 60;
        }

        var jobLow = job.SalaryMin ?? job.SalaryMax!.Value;
        var jobHigh = job.SalaryMax ?? job.SalaryMin!.Value;
        var min = profile.MinimumSalary.Value;

        if (jobLow >= min)
        {
            return 100;
        }

        if (jobHigh >= min)
        {
            return 80;
        }

        if (jobHigh >= min * 0.9m)
        {
            return 50;
        }

        return 20;
    }

    private static double ScoreDomain(string title, string jobText)
    {
        var titleLower = title.ToLowerInvariant();
        var isSoftwareRole = titleLower.Contains("engineer", StringComparison.Ordinal)
            || titleLower.Contains("developer", StringComparison.Ordinal)
            || titleLower.Contains(".net", StringComparison.Ordinal)
            || titleLower.Contains("software", StringComparison.Ordinal);

        if (!isSoftwareRole)
            return 25;

        var signals = new[]
        {
            "software", "backend", "frontend", "full stack", "fullstack", "api", "web",
            "platform", "saas", "cloud", "devops", "engineering"
        };

        var hits = signals.Count(s => jobText.Contains(s, StringComparison.OrdinalIgnoreCase));
        return Math.Clamp(35 + hits * 8, 35, 85);
    }

    private static int ScoreStackAlignment(string title, string jobText)
    {
        var t = title.ToLowerInvariant();
        var text = jobText.ToLowerInvariant();
        var adjustment = 0;

        var hasDotNet = PrimaryStackAnalyzer.HasDotNetPrimaryEvidence(title, jobText);
        var engineeringTitles = new[] { "backend", "full stack", "fullstack", "software engineer", "software developer", "platform engineer", "tech lead", ".net", "c#" };
        var hasEngineeringTitle = engineeringTitles.Any(s => t.Contains(s, StringComparison.Ordinal));

        if (hasEngineeringTitle && hasDotNet)
            adjustment += 10;
        else if (hasEngineeringTitle && !hasDotNet)
            adjustment -= 12;

        var alt = PrimaryStackAnalyzer.DetectExclusiveAltStack(title, jobText);
        if (alt is not null)
            adjustment -= 40;

        var roleFamily = PrimaryStackAnalyzer.DetectIrrelevantRoleFamily(title, jobText);
        if (roleFamily is not null)
            adjustment -= 30;

        var unrelatedRoles = new[]
        {
            "account executive", "sales development", "marketing manager", "product marketing",
            "graphic designer", "ux researcher", "recruiter", "talent acquisition", "customer support"
        };
        if (unrelatedRoles.Any(r => t.Contains(r, StringComparison.Ordinal)))
            adjustment -= 35;

        return adjustment;
    }

    private static bool LocationMatchesPreference(string preference, string jobLocation)
    {
        if (string.IsNullOrWhiteSpace(preference) || string.IsNullOrWhiteSpace(jobLocation))
            return false;

        var pref = preference.Trim().ToLowerInvariant();
        var jobLoc = jobLocation.ToLowerInvariant();

        if (pref is "remote" or "worldwide" or "anywhere" or "global")
            return jobLoc.Contains("remote");

        if (pref is "europe" or "emea" or "eu")
            return ContainsEuropeSignal(jobLoc);

        if (pref is "germany" or "deutschland")
            return LocationPreferenceSemantics.IsInGermany(jobLoc);

        if (pref is "uae" or "united arab emirates" or "dubai")
            return jobLoc.Contains("uae") || jobLoc.Contains("dubai") || jobLoc.Contains("abu dhabi");

        if (pref is "saudi arabia" or "ksa")
            return jobLoc.Contains("saudi") || jobLoc.Contains("riyadh");

        if (pref is "qatar" or "doha")
            return jobLoc.Contains("qatar") || jobLoc.Contains("doha");

        if (pref is "kuwait")
            return jobLoc.Contains("kuwait");

        if (pref is "bahrain")
            return jobLoc.Contains("bahrain");

        if (pref is "oman")
            return jobLoc.Contains("oman");

        return jobLoc.Contains(pref) || pref.Contains(jobLoc);
    }

    private static bool ContainsEuropeSignal(string jobLoc) =>
        jobLoc.Contains("europe") || jobLoc.Contains("emea") || jobLoc.Contains("eu ") ||
        jobLoc.Contains("germany") || jobLoc.Contains("uk") || jobLoc.Contains("united kingdom") ||
        jobLoc.Contains("ireland") || jobLoc.Contains("netherlands") || jobLoc.Contains("france") ||
        jobLoc.Contains("spain") || jobLoc.Contains("poland") || jobLoc.Contains("portugal") ||
        jobLoc.Contains("sweden") || jobLoc.Contains("norway") || jobLoc.Contains("denmark") ||
        jobLoc.Contains("switzerland") || jobLoc.Contains("austria") || jobLoc.Contains("belgium") ||
        jobLoc.Contains("italy") || jobLoc.Contains("remote - europe") || jobLoc.Contains("remote, europe");

    private MatchDecision ToDecision(int score)
    {
        if (score >= _options.ApplyThreshold)
        {
            return MatchDecision.Apply;
        }

        if (score >= _options.ReviewThreshold)
        {
            return MatchDecision.Review;
        }

        return MatchDecision.Skip;
    }

    private static string BuildExplanation(
        int score,
        MatchDecision decision,
        IReadOnlyList<string> matching,
        IReadOnlyList<string> missing,
        IReadOnlyList<string> unknown,
        IReadOnlyList<string> risks,
        string locationNote,
        double coreScore,
        double experienceScore,
        double titleScore)
    {
        var lines = new List<string>
        {
            $"Score: {score}",
            string.Empty,
            "Strong matches:"
        };

        if (matching.Count == 0)
        {
            lines.Add("* (none detected)");
        }
        else
        {
            lines.AddRange(matching.Select(m => $"* {m}"));
        }

        lines.Add(string.Empty);
        lines.Add("Missing skills (required by job, absent from candidate):");
        if (missing.Count == 0)
        {
            lines.Add("* (none)");
        }
        else
        {
            lines.AddRange(missing.Select(m => $"* {m}"));
        }

        lines.Add(string.Empty);
        lines.Add("Unknown candidate facts:");
        if (unknown.Count == 0)
        {
            lines.Add("* (none)");
        }
        else
        {
            lines.AddRange(unknown.Select(u => $"* {u}"));
        }

        lines.Add(string.Empty);
        lines.Add("Location:");
        lines.Add($"* {locationNote}");

        if (risks.Count > 0)
        {
            lines.Add(string.Empty);
            lines.Add("Risks:");
            lines.AddRange(risks.Select(r => $"* {r}"));
        }

        lines.Add(string.Empty);
        lines.Add($"Core skills component: {coreScore:0}");
        lines.Add($"Experience component: {experienceScore:0}");
        lines.Add($"Title relevance component: {titleScore:0}");
        lines.Add(string.Empty);
        lines.Add("Decision:");
        lines.Add(decision.ToString());

        return string.Join(Environment.NewLine, lines);
    }
}
