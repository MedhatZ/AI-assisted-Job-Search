using JobAgent.Domain.Entities;
using JobAgent.Domain.Enums;

namespace JobAgent.Application.Matching;

/// <summary>
/// Shared stack / geography eligibility used by relevance gate and deterministic scoring.
/// </summary>
public static class PrimaryStackAnalyzer
{
    public static readonly string[] DotNetPrimarySignals =
    [
        ".net", "dotnet", "c#", "csharp", "asp.net", "aspnet", "asp.net core",
        "entity framework", "ef core", "blazor", "wpf", "xamarin", "maui"
    ];

    /// <summary>True primary engineering skills — not transferable secondary skills.</summary>
    public static readonly string[] PrimaryStackSkillNames =
    [
        "c#", "csharp", ".net", "dotnet", "asp.net", "asp.net core", "aspnet",
        "entity framework", "entity framework core", "ef core", "sql server"
    ];

    public static readonly string[] TransferableSkillNames =
    [
        "react", "typescript", "javascript", "rest apis", "rest api", "docker",
        "aws", "azure", "postgresql", "redis", "kubernetes"
    ];

    private static readonly (string Label, string[] Signals)[] ExclusiveAltStacks =
    [
        ("PHP/Laravel", [ "laravel", "php developer", "php engineer", "symfony", "wordpress plugin" ]),
        ("Ruby/Rails", [ "ruby on rails", "rails developer", "rails engineer", "ruby developer" ]),
        ("Java/Spring", [ "spring boot", "java spring", "jvm engineer", "kotlin backend" ]),
        ("Python/Django", [ "django", "flask developer", "fastapi", "python backend" ]),
        ("Node.js", [ "node.js", "nodejs", "express.js", "nest.js", "nestjs" ]),
        ("Go", [ "golang", "go engineer", "go developer" ]),
        ("Salesforce", [ "salesforce developer", "apex developer" ]),
        ("SAP", [ "sap consultant", "abap" ]),
        ("Mobile", [ "swift/ios", "ios engineer", "android engineer", "react native", "flutter developer" ])
    ];

    private static readonly string[] DevOpsOnlySignals =
    [
        "devops engineer", "sre ", "site reliability", "platform ops", "infrastructure engineer",
        "kubernetes administrator", "terraform engineer"
    ];

    private static readonly string[] SecurityOnlySignals =
    [
        "security engineer", "application security", "appsec", "penetration tester",
        "security analyst", "soc analyst", "infosec"
    ];

    private static readonly string[] MlDataOnlySignals =
    [
        "machine learning engineer", "ml engineer", "data scientist", "data engineer",
        "ai researcher", "llm engineer", "mlops engineer"
    ];

    private static readonly string[] RestrictedGeoSignals =
    [
        "brazil", "brasil", "belo horizonte", "são paulo", "sao paulo", "rio de janeiro",
        "mexico", "mexico city", "latam", "latin america", "argentina", "colombia", "chile", "uruguay",
        "india only", "india-based", "candidates in india", "based in india", " india", "india,",
        "us only", "united states only", "must be located in the us", "us-based only",
        "united states", "u.s.", "usa", "canada only", "uk only", "australia only",
        "portland", "oregon", "san francisco", "new york", "seattle", "austin, texas"
    ];

    private static readonly string[] WorldwideRemoteSignals =
    [
        "worldwide", "anywhere", "global remote", "remote worldwide", "work from anywhere",
        "fully remote worldwide", "remote - worldwide", "location: remote"
    ];

    public static bool HasDotNetPrimaryEvidence(string title, string description)
    {
        var text = $"{title}\n{description}".ToLowerInvariant();
        var titleLower = title.ToLowerInvariant();

        if (titleLower.Contains(".net") || titleLower.Contains("c#") || titleLower.Contains("dotnet") ||
            titleLower.Contains("asp.net") || titleLower.Contains("csharp"))
            return true;

        // Strong framework signals — not incidental language laundry lists.
        if (ContainsAffirmative(text, "asp.net") || ContainsAffirmative(text, "aspnet") ||
            ContainsAffirmative(text, "entity framework") || ContainsAffirmative(text, "ef core") ||
            ContainsAffirmative(text, "blazor") || ContainsAffirmative(text, ".net core") ||
            ContainsAffirmative(text, "dotnet") || ContainsAffirmative(text, ".net"))
            return true;

        // Bare C# only counts when it is not one of many interchangeable languages.
        if (ContainsAffirmative(text, "c#") || ContainsAffirmative(text, "csharp"))
            return !IsWeakPolyglotLanguageMention(text, "c#") && !IsWeakPolyglotLanguageMention(text, "csharp");

        return false;
    }

    public static string? DetectExclusiveAltStack(string title, string description)
    {
        var text = $"{title}\n{description}".ToLowerInvariant();
        if (HasDotNetPrimaryEvidence(title, description))
            return null;

        foreach (var (label, signals) in ExclusiveAltStacks)
        {
            if (signals.Any(s => text.Contains(s, StringComparison.Ordinal) || title.Contains(s, StringComparison.OrdinalIgnoreCase)))
                return label;
        }

        // PHP without Laravel still exclusive when mentioned as primary language and no .NET.
        if ((text.Contains(" php", StringComparison.Ordinal) || text.StartsWith("php", StringComparison.Ordinal) ||
             text.Contains("php,", StringComparison.Ordinal) || text.Contains("php/", StringComparison.Ordinal)) &&
            (text.Contains("laravel", StringComparison.Ordinal) || text.Contains("backend", StringComparison.Ordinal) ||
             title.Contains("php", StringComparison.OrdinalIgnoreCase)))
            return "PHP";

        return null;
    }

    public static string DetectPrimaryStackLabel(string title, string description)
    {
        if (HasDotNetPrimaryEvidence(title, description))
            return ".NET/C#";

        return DetectExclusiveAltStack(title, description) ?? "Unknown/General";
    }

    public static string? DetectIrrelevantRoleFamily(string title, string description)
    {
        var titleLower = title.ToLowerInvariant();
        var text = $"{title}\n{description}".ToLowerInvariant();
        var hasDotNet = HasDotNetPrimaryEvidence(title, description);

        if (!hasDotNet && DevOpsOnlySignals.Any(s => titleLower.Contains(s.Trim(), StringComparison.Ordinal) ||
                                                     text.Contains(s, StringComparison.Ordinal)))
        {
            // Allow if substantial backend/.NET engineering is also required.
            if (!text.Contains("c#", StringComparison.Ordinal) && !text.Contains(".net", StringComparison.Ordinal) &&
                !text.Contains("backend engineer", StringComparison.Ordinal) &&
                !text.Contains("software engineer", StringComparison.Ordinal))
                return "DevOps/SRE-only";
            if (titleLower.Contains("devops") || titleLower.Contains("sre") || titleLower.Contains("site reliability"))
                return "DevOps/SRE-only";
        }

        if (!hasDotNet && SecurityOnlySignals.Any(s => titleLower.Contains(s.Trim(), StringComparison.Ordinal)))
            return "Security-only";

        if (!hasDotNet && MlDataOnlySignals.Any(s => titleLower.Contains(s.Trim(), StringComparison.Ordinal)))
            return "ML/Data-only";

        // Frontend-only React without backend/.NET
        if ((titleLower.Contains("frontend") || titleLower.Contains("front-end") || titleLower.Contains("front end")) &&
            !hasDotNet &&
            !text.Contains("asp.net", StringComparison.Ordinal) &&
            !text.Contains("backend", StringComparison.Ordinal))
            return "Frontend-only";

        return null;
    }

    public static bool IsPrimaryStackSkill(string skillName)
    {
        var n = skillName.Trim().ToLowerInvariant();
        return PrimaryStackSkillNames.Any(p => n == p || n.Contains(p) || p.Contains(n));
    }

    public static bool IsTransferableSkill(string skillName)
    {
        var n = skillName.Trim().ToLowerInvariant();
        return TransferableSkillNames.Any(t => n == t || n.Contains(t));
    }

    public static bool IsGeoRestricted(string? location, string description, WorkMode workMode)
    {
        var loc = (location ?? "").Trim().ToLowerInvariant();
        var descriptionLower = (description ?? "").ToLowerInvariant();
        var blob = $"{loc}\n{descriptionLower}";
        if (string.IsNullOrWhiteSpace(blob))
            return false;

        // Concrete job.Location outside preferred zones always restricts — even when the
        // description mentions "worldwide" partners/customers (marketing language).
        if (!string.IsNullOrWhiteSpace(loc) &&
            loc is not ("remote" or "worldwide" or "anywhere" or "global" or "remote - worldwide"))
        {
            if (ContainsNonPreferredRegion(loc))
                return true;
            if (!ContainsEuropeOrPreferredZone(loc) && LooksLikeSpecificPlace(loc))
                return true;
        }

        // Explicit residency / geo-fence language in the posting.
        if (descriptionLower.Contains("located in", StringComparison.Ordinal) ||
            descriptionLower.Contains("based in", StringComparison.Ordinal) ||
            descriptionLower.Contains("candidates in", StringComparison.Ordinal) ||
            descriptionLower.Contains("residing in", StringComparison.Ordinal) ||
            descriptionLower.Contains("must live in", StringComparison.Ordinal) ||
            descriptionLower.Contains("candidates who are based", StringComparison.Ordinal))
        {
            if (ContainsNonPreferredRegion(descriptionLower))
                return true;
        }

        if (RestrictedGeoSignals.Any(s => descriptionLower.Contains(s, StringComparison.Ordinal)) &&
            !ContainsEuropeOrPreferredZone(loc) &&
            loc is not ("remote" or "worldwide" or "anywhere" or "global" or ""))
            return true;

        // Explicit worldwide remote (location field or clear remote-worldwide phrasing).
        if (WorldwideRemoteSignals.Any(s => loc.Contains(s, StringComparison.Ordinal)) ||
            WorldwideRemoteSignals.Any(s => descriptionLower.Contains(s, StringComparison.Ordinal)))
            return false;

        if (ContainsNonPreferredRegion(blob))
            return true;

        return false;
    }

    private static bool LooksLikeSpecificPlace(string loc)
    {
        if (loc.Contains(',') || loc.Contains('/'))
            return true;
        // Single-token country/city names (e.g. India, Portland) — not bare "Remote".
        return loc.Length >= 3 && !loc.Contains("remote", StringComparison.Ordinal);
    }

    /// <summary>
    /// Detects laundry-list mentions like "python, javascript, java, c#, or sql"
    /// where C# is interchangeable with unrelated stacks — not a primary requirement.
    /// </summary>
    private static bool IsWeakPolyglotLanguageMention(string text, string signal)
    {
        var idx = text.IndexOf(signal, StringComparison.Ordinal);
        if (idx < 0)
            return false;

        var start = Math.Max(0, idx - 80);
        var len = Math.Min(text.Length - start, signal.Length + 160);
        var window = text.Substring(start, len);

        string[] others = ["python", "javascript", "java", "ruby", "php", "golang", "kotlin", "scala", "typescript", "sql"];
        var otherHits = others.Count(o =>
            !signal.Contains(o, StringComparison.Ordinal) &&
            window.Contains(o, StringComparison.Ordinal));

        var looksLikeList = window.Contains(',') && (window.Contains(" or ") || window.Contains(" and/or ") || window.Contains("/"));
        return looksLikeList && otherHits >= 2;
    }

    public static bool IsLocationEligible(CandidateProfile profile, Job job)
    {
        if (profile.PreferredLocations.Count == 0)
            return true;

        var location = job.Location ?? "";
        var description = job.Description ?? "";

        if (!IsGeoRestricted(location, description, job.WorkMode))
        {
            // Unrestricted remote / no geo fence: eligible if candidate accepts remote/hybrid/onsite accordingly.
            if (job.WorkMode == WorkMode.Remote)
                return profile.PreferredWorkMode is WorkMode.Remote or WorkMode.Hybrid or WorkMode.Unknown
                       || profile.PreferredLocations.Any(IsRemotePreference);
            return IsLocationCompatibleWithPreferences(profile.PreferredLocations, location);
        }

        // Geo-restricted: preferred list must match the restricted LOCATION (not incidental
        // mentions of Europe/UAE inside a global company description).
        var locationFocus = string.IsNullOrWhiteSpace(job.Location) ? $"{job.Location}\n{job.Description}" : job.Location!;
        return IsLocationCompatibleWithPreferences(profile.PreferredLocations, locationFocus, allowBareRemote: false);
    }

    public static string? LocationBlockReason(CandidateProfile profile, Job job)
    {
        if (IsLocationEligible(profile, job))
            return null;

        return $"Location/geography not eligible for candidate preferences ({string.Join(", ", profile.PreferredLocations)}). Job location: '{job.Location ?? "n/a"}'.";
    }

    public static bool ContainsAffirmative(string text, string signal)
    {
        if (!text.Contains(signal, StringComparison.Ordinal))
            return false;

        var idx = 0;
        while ((idx = text.IndexOf(signal, idx, StringComparison.Ordinal)) >= 0)
        {
            var prefix = text.Substring(Math.Max(0, idx - 15), Math.Min(idx, 15));
            if (!prefix.Contains("no ", StringComparison.Ordinal) &&
                !prefix.Contains("without ", StringComparison.Ordinal) &&
                !prefix.Contains("not ", StringComparison.Ordinal))
            {
                return true;
            }

            idx += signal.Length;
        }

        return false;
    }

    private static bool IsRemotePreference(string preference)
    {
        var p = preference.Trim().ToLowerInvariant();
        return p is "remote" or "worldwide" or "anywhere" or "global";
    }

    private static bool ContainsEuropeOrPreferredZone(string blob)
    {
        var l = blob.ToLowerInvariant();
        return l.Contains("europe") || l.Contains("emea") || l.Contains("eu ") || l.Contains("germany") ||
               l.Contains("berlin") || l.Contains("munich") || l.Contains("deutschland") ||
               l.Contains("netherlands") || l.Contains("amsterdam") || l.Contains("portugal") ||
               l.Contains("spain") || l.Contains("france") || l.Contains("poland") ||
               l.Contains("uae") || l.Contains("dubai") || l.Contains("egypt") || l.Contains("cairo") ||
               l.Contains("saudi") || l.Contains("qatar") || l.Contains("kuwait") || l.Contains("bahrain");
    }

    private static bool ContainsNonPreferredRegion(string blob)
    {
        var l = blob.ToLowerInvariant();
        if (ContainsEuropeOrPreferredZone(l))
            return false;
        return RestrictedGeoSignals.Any(s => l.Contains(s, StringComparison.Ordinal)) ||
               l.Contains("brazil") || l.Contains("mexico") || l.Contains("india") ||
               l.Contains("latam") || l.Contains("philippines") || l.Contains("nigeria") ||
               l.Contains("united states") || l.Contains("usa") || l.Contains("u.s.");
    }

    private static bool IsLocationCompatibleWithPreferences(
        IReadOnlyList<string> preferred,
        string jobLocationOrBlob,
        bool allowBareRemote = true)
    {
        var jobLoc = jobLocationOrBlob.ToLowerInvariant();
        foreach (var loc in preferred)
        {
            var preference = loc.Trim().ToLowerInvariant();
            if (string.IsNullOrEmpty(preference))
                continue;

            if (preference is "remote" or "worldwide" or "anywhere" or "global")
            {
                // Bare remote preference only matches unrestricted / worldwide postings.
                // Never treat the word "remote" inside a geo-fenced description as a match.
                if (!allowBareRemote)
                    continue;

                if (WorldwideRemoteSignals.Any(s => jobLoc.Contains(s, StringComparison.Ordinal)) ||
                    jobLoc.Trim() is "remote" or "" ||
                    (!ContainsNonPreferredRegion(jobLoc) && !jobLoc.Contains(',')))
                    return true;
                continue;
            }

            if (preference is "europe" or "emea" or "eu")
            {
                if (ContainsEuropeOrPreferredZone(jobLoc) || jobLoc.Contains("europe") || jobLoc.Contains("emea"))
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

            if (preference is "egypt" or "cairo")
            {
                if (jobLoc.Contains("egypt") || jobLoc.Contains("cairo"))
                    return true;
            }

            if (preference is "saudi arabia" or "ksa" or "riyadh")
            {
                if (jobLoc.Contains("saudi") || jobLoc.Contains("riyadh") || jobLoc.Contains("ksa"))
                    return true;
            }

            if (jobLoc.Contains(preference, StringComparison.Ordinal))
                return true;
        }

        return false;
    }
}
