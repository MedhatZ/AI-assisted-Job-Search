using JobAgent.Application.Common;
using JobAgent.Application.JobSources;
using JobAgent.Application.Phase5;
using JobAgent.Domain.Entities;
using JobAgent.Domain.Enums;

namespace JobAgent.Application.Matching;

public sealed class JobRelevanceResult
{
    public JobCandidateRelevance Status { get; init; }
    public required string Reason { get; init; }
    public bool IsSoftwareRole { get; init; }
    public string? RejectionCategory { get; init; }
    public string? PrimaryStackDetected { get; init; }
}

public interface IJobRelevanceEvaluator
{
    JobRelevanceResult Evaluate(
        CandidateProfile profile,
        Job job,
        IReadOnlyList<JobSearchProfile> searchProfiles);
}

/// <summary>
/// Candidate-aware gate: only jobs with primary-stack and location eligibility become opportunities.
/// </summary>
public sealed class JobRelevanceEvaluator : IJobRelevanceEvaluator
{
    private static readonly string[] IrrelevantTitleFamilies =
    [
        "product manager", "product management", "program manager", "project manager",
        "marketing", "brand manager", "content marketing", "growth marketing",
        "sales", "account executive", "business development", "sales development",
        "recruiter", "talent acquisition", "human resources", "people operations",
        "customer success", "customer support", "support specialist", "technical support",
        "graphic designer", "product designer", "ux researcher", "visual designer",
        "finance", "accountant", "controller", "legal counsel", "paralegal",
        "competitive intelligence", "solution consultant", "value engineer",
        "data analyst", "business analyst", "operations analyst",
        "office manager", "executive assistant", "copywriter",
        "incident manager", "service delivery manager"
    ];

    private static readonly string[] SoftwareTitleSignals =
    [
        "software engineer", "software developer", "backend engineer", "backend developer",
        "full stack", "fullstack", "full-stack", ".net", "dotnet", "c#", "csharp",
        "asp.net", "aspnet", "platform engineer", "tech lead", "technical lead",
        "engineering manager", "staff engineer", "principal engineer", "developer",
        "programmer", "architect", "team lead"
    ];

    public JobRelevanceResult Evaluate(
        CandidateProfile profile,
        Job job,
        IReadOnlyList<JobSearchProfile> searchProfiles)
    {
        var title = job.Title.ToLowerInvariant();
        var text = $"{job.Title}\n{job.Description}".ToLowerInvariant();
        var stackLabel = PrimaryStackAnalyzer.DetectPrimaryStackLabel(job.Title, job.Description);

        foreach (var excluded in CollectExcludedKeywords(searchProfiles))
        {
            if (KeywordMatcher.ContainsKeyword(text, excluded))
                return Irrelevant($"Excluded keyword: {excluded}", "ExcludedKeyword", stackLabel);
        }

        var locationReason = PrimaryStackAnalyzer.LocationBlockReason(profile, job);
        if (locationReason is not null)
            return Irrelevant(locationReason, "Location", stackLabel);

        var roleFamily = PrimaryStackAnalyzer.DetectIrrelevantRoleFamily(job.Title, job.Description);
        if (roleFamily is not null)
            return Irrelevant($"Irrelevant role family: {roleFamily}.", "RoleFamily", stackLabel);

        var altStack = PrimaryStackAnalyzer.DetectExclusiveAltStack(job.Title, job.Description);
        if (altStack is not null)
            return Irrelevant($"Primary stack mismatch: {altStack} role without .NET/C#.", "Stack", stackLabel);

        if (IsEngineeringManagerNonSoftware(title, text))
            return Irrelevant("Non-software engineering management role.", "RoleFamily", stackLabel);

        foreach (var family in IrrelevantTitleFamilies)
        {
            if (title.Contains(family, StringComparison.Ordinal))
            {
                if (IsSalvageableSoftwareTitle(title, text))
                    break;
                return Irrelevant($"Unrelated job family: {family}.", "RoleFamily", stackLabel);
            }
        }

        var isSoftwareRole = SoftwareTitleSignals.Any(s => title.Contains(s, StringComparison.Ordinal))
            || title.Contains("engineer", StringComparison.Ordinal)
            || title.Contains("developer", StringComparison.Ordinal);

        if (!isSoftwareRole)
            return Irrelevant("Title is not a software engineering role.", "RoleFamily", stackLabel);

        var hasDotNet = PrimaryStackAnalyzer.HasDotNetPrimaryEvidence(job.Title, job.Description);
        var searchSkillHits = searchProfiles
            .SelectMany(p => JsonList.Parse(p.RequiredSkillsJson))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Count(skill => TechnologyNormalizer.TextContainsSkill(text, skill) &&
                            PrimaryStackAnalyzer.IsPrimaryStackSkill(skill));

        var titleImpliesDotNet = title.Contains(".net", StringComparison.Ordinal)
            || title.Contains("c#", StringComparison.Ordinal)
            || title.Contains("dotnet", StringComparison.Ordinal)
            || title.Contains("asp.net", StringComparison.Ordinal);

        // Generic titles (Staff Engineer, Software Architect) require stack evidence.
        var isGenericTitle = title.Contains("staff engineer", StringComparison.Ordinal)
            || title.Contains("principal engineer", StringComparison.Ordinal)
            || title.Contains("software architect", StringComparison.Ordinal)
            || title.Contains("solution architect", StringComparison.Ordinal)
            || title.Contains("solutions architect", StringComparison.Ordinal)
            || title.Contains("product engineer", StringComparison.Ordinal)
            || title.Contains("advisory partner", StringComparison.Ordinal)
            || title.Contains("pre-sales", StringComparison.Ordinal)
            || title.Contains("presales", StringComparison.Ordinal);

        if (titleImpliesDotNet || hasDotNet)
            return Relevant("Strong .NET/C# primary stack alignment.", stackLabel);

        if (searchSkillHits >= 1)
            return Relevant("Search profile primary-stack skill alignment.", stackLabel);

        if (isGenericTitle)
            return Irrelevant("Generic engineering title without .NET/C# primary stack evidence.", "Stack", stackLabel);

        // Profile primary skills (C#/.NET/ASP.NET/EF/SQL Server) must appear — transferable alone is insufficient.
        var primaryHits = profile.Skills
            .Where(s => s.Skill is not null && (s.IsCore || PrimaryStackAnalyzer.IsPrimaryStackSkill(s.Skill.Name)))
            .Count(s => PrimaryStackAnalyzer.IsPrimaryStackSkill(s.Skill!.Name) &&
                        TechnologyNormalizer.TextContainsSkill(text, s.Skill.Name));

        if (primaryHits >= 1 &&
            (title.Contains("backend", StringComparison.Ordinal) ||
             title.Contains("full stack", StringComparison.Ordinal) ||
             title.Contains("fullstack", StringComparison.Ordinal) ||
             title.Contains(".net", StringComparison.Ordinal)))
        {
            return Relevant($"Primary stack skill hit ({primaryHits}) on backend/full-stack title.", stackLabel);
        }

        return Irrelevant("Insufficient .NET/C# primary stack alignment for this candidate.", "Stack", stackLabel);
    }

    private static bool IsSalvageableSoftwareTitle(string title, string text) =>
        title.Contains("engineer", StringComparison.Ordinal) &&
        PrimaryStackAnalyzer.HasDotNetPrimaryEvidence(title, text);

    private static bool IsEngineeringManagerNonSoftware(string title, string text)
    {
        if (!title.Contains("engineering manager", StringComparison.Ordinal))
            return false;

        return !PrimaryStackAnalyzer.HasDotNetPrimaryEvidence(title, text) &&
               !text.Contains("software", StringComparison.Ordinal) &&
               !text.Contains("backend", StringComparison.Ordinal) &&
               !text.Contains("platform", StringComparison.Ordinal);
    }

    private static IEnumerable<string> CollectExcludedKeywords(IReadOnlyList<JobSearchProfile> profiles) =>
        profiles.SelectMany(p => JsonList.Parse(p.ExcludedKeywordsJson)).Distinct(StringComparer.OrdinalIgnoreCase);

    private static JobRelevanceResult Relevant(string reason, string? stack) =>
        new()
        {
            Status = JobCandidateRelevance.Relevant,
            Reason = reason,
            IsSoftwareRole = true,
            PrimaryStackDetected = stack
        };

    private static JobRelevanceResult Irrelevant(string reason, string category, string? stack) =>
        new()
        {
            Status = JobCandidateRelevance.Irrelevant,
            Reason = reason,
            IsSoftwareRole = false,
            RejectionCategory = category,
            PrimaryStackDetected = stack
        };
}
