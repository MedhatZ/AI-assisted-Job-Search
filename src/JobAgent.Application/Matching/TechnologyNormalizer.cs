using System.Text.RegularExpressions;
using JobAgent.Application.Common;

namespace JobAgent.Application.Matching;

public static class TechnologyNormalizer
{
    private static readonly Dictionary<string, string> CanonicalMap = new(StringComparer.OrdinalIgnoreCase)
    {
        [".net"] = "dotnet",
        [".net core"] = "dotnet",
        ["dotnet"] = "dotnet",
        ["dotnet core"] = "dotnet",
        ["asp.net"] = "aspnetcore",
        ["asp.net core"] = "aspnetcore",
        ["aspnet"] = "aspnetcore",
        ["aspnet core"] = "aspnetcore",
        ["aspnetcore"] = "aspnetcore",
        ["c#"] = "csharp",
        ["csharp"] = "csharp",
        ["c sharp"] = "csharp",
        ["sql server"] = "sqlserver",
        ["mssql"] = "sqlserver",
        ["ms sql"] = "sqlserver",
        ["microsoft sql server"] = "sqlserver",
        ["sqlserver"] = "sqlserver",
        ["postgresql"] = "postgresql",
        ["postgres"] = "postgresql",
        ["entity framework"] = "efcore",
        ["entity framework core"] = "efcore",
        ["ef core"] = "efcore",
        ["efcore"] = "efcore",
        ["react.js"] = "react",
        ["reactjs"] = "react",
        ["react"] = "react",
        ["node.js"] = "nodejs",
        ["nodejs"] = "nodejs",
        ["typescript"] = "typescript",
        ["ts"] = "typescript",
        ["javascript"] = "javascript",
        ["js"] = "javascript",
        ["rest"] = "restapi",
        ["rest api"] = "restapi",
        ["rest apis"] = "restapi",
        ["restful"] = "restapi",
        ["restful api"] = "restapi",
        ["restful apis"] = "restapi",
        ["web api"] = "restapi",
        ["amazon web services"] = "aws",
        ["aws"] = "aws",
        ["azure"] = "azure",
        ["microsoft azure"] = "azure",
        ["docker"] = "docker",
        ["kubernetes"] = "kubernetes",
        ["k8s"] = "kubernetes",
        ["ci/cd"] = "cicd",
        ["cicd"] = "cicd",
        ["blazor"] = "blazor",
        ["signalr"] = "signalr",
        ["redis"] = "redis",
        ["rabbitmq"] = "rabbitmq",
        ["kafka"] = "kafka",
        ["graphql"] = "graphql",
        ["angular"] = "angular",
        ["vue"] = "vue",
        ["vue.js"] = "vue",
        ["vuejs"] = "vue",
        ["xunit"] = "xunit",
        ["nunit"] = "nunit",
        ["linq"] = "linq",
        ["oop"] = "oop",
        ["object oriented"] = "oop",
        ["object-oriented"] = "oop",
        ["objektorientierter"] = "oop",
        ["objektorientierte"] = "oop",
        ["solid"] = "solid",
        ["microservices"] = "microservices",
        ["clean architecture"] = "cleanarchitecture",
        ["ddd"] = "ddd",
        ["domain driven design"] = "ddd",
        ["git"] = "git",
        ["versionskontrolle"] = "git",
        ["versionskontrollsystemen"] = "git",
        ["versionskontrollsystem"] = "git",
        ["mvc"] = "mvc",
        ["asp.net mvc"] = "mvc",
        ["aspnet mvc"] = "mvc",
        ["design patterns"] = "designpatterns",
        ["design pattern"] = "designpatterns",
        ["entwurfsmuster"] = "designpatterns"
    };

    public static IReadOnlyCollection<string> KnownCanonicalSkills() =>
        CanonicalMap.Values.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();

    private static readonly Regex NonAlphaNumeric = new(@"[^a-z0-9+#.\s]+", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    public static string Normalize(string? skillName)
    {
        if (string.IsNullOrWhiteSpace(skillName))
        {
            return string.Empty;
        }

        var cleaned = NonAlphaNumeric.Replace(skillName.Trim().ToLowerInvariant(), " ");
        cleaned = Regex.Replace(cleaned, @"\s+", " ").Trim();

        if (CanonicalMap.TryGetValue(cleaned, out var canonical))
        {
            return canonical;
        }

        return cleaned.Replace(" ", string.Empty);
    }

    public static bool AreEquivalent(string? left, string? right)
    {
        var a = Normalize(left);
        var b = Normalize(right);
        return !string.IsNullOrEmpty(a) && a == b;
    }

    public static bool TextContainsSkill(string text, string skillName)
    {
        var canonical = Normalize(skillName);
        if (string.IsNullOrEmpty(canonical) || string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        // Prefer word-boundary matching so "git" does not match "digital".
        foreach (var pair in CanonicalMap.Where(p => p.Value == canonical))
        {
            if (KeywordMatcher.ContainsKeyword(text, pair.Key))
                return true;
        }

        if (KeywordMatcher.ContainsKeyword(text, skillName))
            return true;

        if (KeywordMatcher.ContainsKeyword(text, canonical))
            return true;

        // Multi-word display forms (e.g. "Entity Framework Core").
        if (skillName.Contains(' ') && KeywordMatcher.ContainsKeyword(text, skillName))
            return true;

        return false;
    }
}
