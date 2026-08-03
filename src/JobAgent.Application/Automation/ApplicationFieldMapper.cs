using System.Text.RegularExpressions;
using JobAgent.Application.Answers;
using JobAgent.Domain.Entities;
using JobAgent.Application.Options;
using JobAgent.Application.Services;
using Microsoft.Extensions.Options;

namespace JobAgent.Application.Automation;

public sealed class ApplicationFieldMapper : IApplicationFieldMapper
{
    private static readonly (string Key, string[] Aliases)[] FieldDefinitions =
    [
        ("first_name", ["first name", "firstname", "given name"]),
        ("last_name", ["last name", "lastname", "surname", "family name"]),
        ("full_name", ["full name", "name", "your name", "candidate name"]),
        ("email", ["email", "e-mail", "email address"]),
        ("phone", ["phone", "phone number", "mobile", "telephone"]),
        ("location", ["location", "city", "current location", "where are you based"]),
        ("linkedin", ["linkedin", "linkedin url", "linkedin profile"]),
        ("github", ["github", "github url", "github profile"]),
        ("portfolio", ["portfolio", "website", "personal website", "portfolio url"]),
        ("current_company", ["current company", "company", "employer"]),
        ("current_title", ["current title", "title", "job title", "current role"]),
        ("years_of_experience", ["years of experience", "experience", "yoe", "years experience"]),
        ("expected_salary", ["expected salary", "salary expectation", "desired salary", "compensation expectation"]),
        ("current_salary", ["current salary", "current compensation"]),
        ("notice_period", ["notice period", "availability", "when can you start", "start date"]),
        ("work_authorization", ["work authorization", "authorized to work", "work permit", "right to work"]),
        ("sponsorship", ["sponsorship", "visa sponsorship", "require sponsorship"]),
        ("remote_preference", ["remote preference", "work mode", "preferred work mode", "remote"]),
    ];

    private readonly IOptions<ApplicationAutomationOptions> _options;

    public ApplicationFieldMapper(IOptions<ApplicationAutomationOptions> options)
    {
        _options = options;
    }

    public Task<IReadOnlyDictionary<string, MappedApplicationField>> MapAsync(
        CandidateProfile profile,
        IReadOnlyList<VerifiedAnswerSnapshot> verifiedAnswers,
        CancellationToken cancellationToken = default)
    {
        var map = new Dictionary<string, MappedApplicationField>(StringComparer.OrdinalIgnoreCase);
        var (first, last) = SplitName(profile.FullName);

        Add(map, "full_name", "Full Name", profile.FullName, required: true);
        Add(map, "first_name", "First Name", first, required: true);
        Add(map, "last_name", "Last Name", last, required: true);
        Add(map, "current_title", "Current Title", profile.CurrentTitle, required: false);
        Add(map, "years_of_experience", "Years of Experience", profile.YearsOfExperience.ToString("0.##"), required: false);
        Add(map, "location", "Location",
            profile.PreferredLocations.Count > 0 ? string.Join(", ", profile.PreferredLocations) : null,
            required: false);
        Add(map, "expected_salary", "Expected Salary",
            profile.MinimumSalary is null ? null : $"{profile.MinimumSalary} {profile.Currency}".Trim(),
            required: false);
        Add(map, "remote_preference", "Remote Preference", profile.PreferredWorkMode.ToString(), required: false);

        foreach (var (key, aliases) in FieldDefinitions)
        {
            if (map.TryGetValue(key, out var existing) && !string.IsNullOrWhiteSpace(existing.Value))
            {
                continue;
            }

            var match = FindAnswer(verifiedAnswers, aliases);
            if (match is not null)
            {
                Add(map, key, Humanize(key), match.Answer, required: IsRequired(key), confidence: match.Confidence);
            }
            else if (!map.ContainsKey(key))
            {
                Add(map, key, Humanize(key), null, required: IsRequired(key));
            }
        }

        return Task.FromResult<IReadOnlyDictionary<string, MappedApplicationField>>(map);
    }

    private VerifiedAnswerSnapshot? FindAnswer(IReadOnlyList<VerifiedAnswerSnapshot> answers, string[] aliases)
    {
        var threshold = _options.Value.AnswerConfidenceThreshold;
        VerifiedAnswerSnapshot? best = null;
        foreach (var answer in answers)
        {
            var normalized = QuestionNormalizer.Normalize(answer.Question);
            foreach (var alias in aliases)
            {
                var aliasNorm = QuestionNormalizer.Normalize(alias);
                if (normalized == aliasNorm || normalized.Contains(aliasNorm, StringComparison.Ordinal))
                {
                    if (answer.Confidence < threshold)
                    {
                        continue;
                    }

                    if (best is null || answer.Confidence > best.Confidence)
                    {
                        best = answer;
                    }
                }
            }
        }

        return best;
    }

    private static void Add(
        IDictionary<string, MappedApplicationField> map,
        string key,
        string label,
        string? value,
        bool required,
        double? confidence = null)
    {
        map[key] = new MappedApplicationField(key, label, value, required, !string.IsNullOrWhiteSpace(value));
        _ = confidence;
    }

    private static bool IsRequired(string key) =>
        key is "first_name" or "last_name" or "full_name" or "email";

    private static (string? First, string? Last) SplitName(string fullName)
    {
        if (string.IsNullOrWhiteSpace(fullName))
        {
            return (null, null);
        }

        var parts = Regex.Split(fullName.Trim(), @"\s+");
        if (parts.Length == 1)
        {
            return (parts[0], null);
        }

        return (parts[0], string.Join(' ', parts.Skip(1)));
    }

    private static string Humanize(string key) =>
        string.Join(' ', key.Split('_').Select(p => char.ToUpperInvariant(p[0]) + p[1..]));
}
