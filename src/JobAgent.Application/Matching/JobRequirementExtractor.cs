using System.Text.RegularExpressions;

namespace JobAgent.Application.Matching;

/// <summary>
/// Extracts technology requirements from a job posting and compares them to candidate skills.
/// Missing skills = job-required technologies the candidate does not have.
/// </summary>
public static class JobRequirementExtractor
{
    /// <summary>Display name per canonical key (longest alias preferred).</summary>
    private static readonly Dictionary<string, string> DisplayNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["dotnet"] = ".NET",
        ["aspnetcore"] = "ASP.NET",
        ["csharp"] = "C#",
        ["sqlserver"] = "SQL Server",
        ["postgresql"] = "PostgreSQL",
        ["efcore"] = "Entity Framework Core",
        ["react"] = "React",
        ["angular"] = "Angular",
        ["vue"] = "Vue",
        ["nodejs"] = "Node.js",
        ["typescript"] = "TypeScript",
        ["javascript"] = "JavaScript",
        ["restapi"] = "Web API",
        ["aws"] = "AWS",
        ["azure"] = "Azure",
        ["docker"] = "Docker",
        ["kubernetes"] = "Kubernetes",
        ["redis"] = "Redis",
        ["git"] = "Git",
        ["mvc"] = "MVC",
        ["designpatterns"] = "Design Patterns",
        ["oop"] = "OOP",
        ["solid"] = "SOLID",
        ["microservices"] = "Microservices",
        ["blazor"] = "Blazor",
        ["signalr"] = "SignalR",
        ["graphql"] = "GraphQL",
        ["rabbitmq"] = "RabbitMQ",
        ["kafka"] = "Kafka",
        ["cicd"] = "CI/CD",
        ["xunit"] = "xUnit",
        ["nunit"] = "NUnit",
        ["linq"] = "LINQ",
        ["ddd"] = "DDD",
        ["cleanarchitecture"] = "Clean Architecture"
    };

    /// <summary>Alternative groups: having any member covers the others for missing-skill purposes.</summary>
    private static readonly string[][] AlternativeGroups =
    [
        ["react", "angular", "vue"],
        ["sqlserver", "postgresql"],
        ["xunit", "nunit"]
    ];

    public static IReadOnlyList<string> ExtractRequiredTechnologies(string? title, string? description)
    {
        var text = $"{title}\n{description}";
        if (string.IsNullOrWhiteSpace(text))
            return [];

        var found = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var canonical in TechnologyNormalizer.KnownCanonicalSkills())
        {
            if (TechnologyNormalizer.TextContainsSkill(text, canonical) ||
                TechnologyNormalizer.TextContainsSkill(text, DisplayNames.GetValueOrDefault(canonical, canonical)))
            {
                found.Add(canonical);
            }
        }

        // Prefer display names in a stable order.
        return found
            .Select(c => DisplayNames.GetValueOrDefault(c, c))
            .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public static IReadOnlyList<string> FindMissingSkills(
        IEnumerable<string> jobRequirements,
        IEnumerable<string> candidateSkillNames)
    {
        var candidateCanonical = candidateSkillNames
            .Select(TechnologyNormalizer.Normalize)
            .Where(n => n.Length > 0)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        // Expand alternative coverage: if candidate has React, Angular is covered for "e.g." style lists.
        ExpandAlternatives(candidateCanonical);

        var missing = new List<string>();
        foreach (var requirement in jobRequirements)
        {
            var canonical = TechnologyNormalizer.Normalize(requirement);
            if (canonical.Length == 0)
                continue;

            if (candidateCanonical.Contains(canonical))
                continue;

            if (IsCoveredByAlternative(canonical, candidateCanonical))
                continue;

            var display = DisplayNames.GetValueOrDefault(canonical, requirement);
            if (!missing.Any(m => TechnologyNormalizer.AreEquivalent(m, display)))
                missing.Add(display);
        }

        return missing;
    }

    public static bool CandidateHasSkill(IEnumerable<string> candidateSkillNames, string requirement)
    {
        var candidateCanonical = candidateSkillNames
            .Select(TechnologyNormalizer.Normalize)
            .Where(n => n.Length > 0)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        ExpandAlternatives(candidateCanonical);

        var canonical = TechnologyNormalizer.Normalize(requirement);
        if (canonical.Length == 0)
            return false;

        return candidateCanonical.Contains(canonical) || IsCoveredByAlternative(canonical, candidateCanonical);
    }

    public static IReadOnlyList<string> DetectUnknownRequirements(string? title, string? description)
    {
        var text = $"{title}\n{description}";
        if (string.IsNullOrWhiteSpace(text))
            return [];

        var unknown = new List<string>();
        var lower = text.ToLowerInvariant();

        if (Regex.IsMatch(lower, @"\b(deutsch|german)\b.*\b(c1|c2|b2|flie[sß]end|fluent|kenntnisse)\b") ||
            Regex.IsMatch(lower, @"\b(flie[sß]end|fluent|c1|c2)\b.*\b(deutsch|german)\b") ||
            lower.Contains("gute deutsch") || lower.Contains("german language") ||
            lower.Contains("deutsch- (c1)") || lower.Contains("deutsch (c1)"))
        {
            unknown.Add("German language proficiency (not confirmed in candidate facts)");
        }

        if (Regex.IsMatch(lower, @"\b(abgeschlossenes studium|university degree|bachelor|master'?s degree|computer science degree|studium in informatik)\b") ||
            lower.Contains("vergleichbare qualifikation") && lower.Contains("studium"))
        {
            unknown.Add("Formal degree/education (not confirmed in candidate facts)");
        }

        return unknown;
    }

    public static IReadOnlyList<string> DetectRisks(
        CandidateProfileYears profileYears,
        string? jobTitle,
        string? description,
        bool salaryDisclosed)
    {
        var risks = new List<string>();
        var title = jobTitle ?? string.Empty;
        var lowerTitle = title.ToLowerInvariant();

        var juniorOrUnleveled = !lowerTitle.Contains("senior") && !lowerTitle.Contains("lead") &&
                                !lowerTitle.Contains("principal") && !lowerTitle.Contains("staff") &&
                                !lowerTitle.Contains("architect");
        if (profileYears.YearsOfExperience >= 12 && juniorOrUnleveled)
        {
            risks.Add("Possible overqualification — candidate seniority may exceed the role level");
        }

        if (!salaryDisclosed)
        {
            risks.Add("Salary not disclosed — compensation fit is unknown");
        }

        return risks;
    }

    private static void ExpandAlternatives(HashSet<string> candidateCanonical)
    {
        foreach (var group in AlternativeGroups)
        {
            if (group.Any(candidateCanonical.Contains))
            {
                foreach (var member in group)
                    candidateCanonical.Add(member);
            }
        }

        // C# / ASP.NET Core imply .NET family coverage for missing-skill checks.
        if (candidateCanonical.Contains("csharp") || candidateCanonical.Contains("aspnetcore"))
            candidateCanonical.Add("dotnet");
        if (candidateCanonical.Contains("dotnet"))
        {
            // Do not auto-add csharp/aspnet — those can still be genuinely missing.
        }
    }

    private static bool IsCoveredByAlternative(string canonical, HashSet<string> candidateCanonical)
    {
        foreach (var group in AlternativeGroups)
        {
            if (group.Contains(canonical, StringComparer.OrdinalIgnoreCase) &&
                group.Any(candidateCanonical.Contains))
                return true;
        }

        return false;
    }

    public readonly record struct CandidateProfileYears(decimal YearsOfExperience);
}
