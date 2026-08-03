using JobAgent.Application.Ai;
using JobAgent.Application.Matching;
using JobAgent.Application.Options;
using JobAgent.Domain.Enums;
using Microsoft.Extensions.Options;

namespace JobAgent.Application.Matching;

public sealed class HybridMatchResult
{
    public int DeterministicScore { get; init; }
    public int? AiFitScore { get; init; }
    public double? AiConfidence { get; init; }
    public int FinalScore { get; init; }
    public MatchDecision Decision { get; init; }
    public string Explanation { get; init; } = string.Empty;
    public IReadOnlyList<string> MatchingSkills { get; init; } = [];
    public IReadOnlyList<string> MissingSkills { get; init; } = [];
    public IReadOnlyList<string> UnknownRequirements { get; init; } = [];
    public IReadOnlyList<string> Risks { get; init; } = [];
    public bool IsBlocked { get; init; }
    public string? BlockReason { get; init; }
    public JobAiAnalysisResult? AiAnalysis { get; init; }
}

public interface IHybridMatchingService
{
    HybridMatchResult Combine(
        JobMatchResult deterministic,
        JobAiAnalysisResult? aiAnalysis);

    MatchDecision Decide(int finalScore, bool isBlocked);
}

public sealed class HybridMatchingService : IHybridMatchingService
{
    private readonly IMatchingConfigurationProvider _configurationProvider;
    private readonly MatchingOptions _fallback;

    public HybridMatchingService(IOptions<MatchingOptions> options, IMatchingConfigurationProvider configurationProvider)
    {
        _fallback = options.Value;
        _configurationProvider = configurationProvider;
        ValidateWeights(_fallback);
    }

    private MatchingOptions ActiveOptions => _configurationProvider.PeekActiveOrFallback();

    public MatchDecision Decide(int finalScore, bool isBlocked)
    {
        var options = ActiveOptions;
        if (isBlocked)
        {
            return MatchDecision.Skip;
        }

        if (finalScore >= options.ApplyThreshold)
        {
            return MatchDecision.Apply;
        }

        if (finalScore >= options.ReviewThreshold)
        {
            return MatchDecision.Review;
        }

        return MatchDecision.Skip;
    }

    public HybridMatchResult Combine(JobMatchResult deterministic, JobAiAnalysisResult? aiAnalysis)
    {
        var options = ActiveOptions;
        // Hard blockers always win — AI cannot override.
        if (deterministic.IsBlocked)
        {
            return new HybridMatchResult
            {
                DeterministicScore = deterministic.Score,
                AiFitScore = aiAnalysis is { Status: AiAnalysisStatus.Succeeded } ? aiAnalysis.FitScore : null,
                AiConfidence = aiAnalysis is { Status: AiAnalysisStatus.Succeeded } ? aiAnalysis.Confidence : null,
                FinalScore = 0,
                Decision = MatchDecision.Skip,
                Explanation = BuildBlockedExplanation(deterministic, aiAnalysis),
                MatchingSkills = deterministic.MatchingSkills,
                MissingSkills = deterministic.MissingSkills,
                UnknownRequirements = deterministic.UnknownRequirements,
                Risks = deterministic.Risks,
                IsBlocked = true,
                BlockReason = deterministic.BlockReason,
                AiAnalysis = aiAnalysis
            };
        }

        int finalScore;
        string explanation;

        if (aiAnalysis is { Status: AiAnalysisStatus.Succeeded })
        {
            var detWeight = options.DeterministicWeight;
            var aiWeight = options.AiWeight;
            finalScore = (int)Math.Clamp(
                Math.Round(deterministic.Score * detWeight + aiAnalysis.FitScore * aiWeight),
                0,
                100);

            explanation = BuildHybridExplanation(deterministic, aiAnalysis, finalScore, detWeight, aiWeight);
        }
        else
        {
            finalScore = deterministic.Score;
            explanation = deterministic.Explanation;
            if (aiAnalysis is { Status: AiAnalysisStatus.Failed })
            {
                explanation += $"{Environment.NewLine}{Environment.NewLine}AI analysis failed: {aiAnalysis.ErrorMessage}. Using deterministic score only.";
            }
        }

        var decision = Decide(finalScore, false);
        var matching = deterministic.MatchingSkills.ToList();
        var missing = deterministic.MissingSkills.ToList();
        var unknown = deterministic.UnknownRequirements.ToList();
        var risks = deterministic.Risks.ToList();
        var candidateSkills = deterministic.CandidateSkillNames;

        if (aiAnalysis is { Status: AiAnalysisStatus.Succeeded })
        {
            foreach (var skill in aiAnalysis.StrongMatches)
            {
                if (!matching.Any(m => TechnologyNormalizer.AreEquivalent(m, skill)))
                {
                    matching.Add(skill);
                }
            }

            foreach (var skill in aiAnalysis.MissingSkills)
            {
                var cleaned = StripQualificationSuffix(skill);
                if (IsUnknownFactPhrase(cleaned))
                {
                    if (!unknown.Any(u => u.Contains(cleaned, StringComparison.OrdinalIgnoreCase)))
                        unknown.Add(cleaned);
                    continue;
                }

                // Never list a skill the candidate already has.
                if (JobRequirementExtractor.CandidateHasSkill(candidateSkills, cleaned))
                    continue;

                if (!missing.Any(m => TechnologyNormalizer.AreEquivalent(m, cleaned)) &&
                    !matching.Any(m => TechnologyNormalizer.AreEquivalent(m, cleaned)))
                {
                    missing.Add(cleaned);
                }
            }

            foreach (var risk in aiAnalysis.Risks)
            {
                if (!risks.Any(r => string.Equals(r, risk, StringComparison.OrdinalIgnoreCase)))
                    risks.Add(risk);
            }
        }

        return new HybridMatchResult
        {
            DeterministicScore = deterministic.Score,
            AiFitScore = aiAnalysis is { Status: AiAnalysisStatus.Succeeded } ? aiAnalysis.FitScore : null,
            AiConfidence = aiAnalysis is { Status: AiAnalysisStatus.Succeeded } ? aiAnalysis.Confidence : null,
            FinalScore = finalScore,
            Decision = decision,
            Explanation = explanation,
            MatchingSkills = matching,
            MissingSkills = missing,
            UnknownRequirements = unknown,
            Risks = risks,
            IsBlocked = false,
            AiAnalysis = aiAnalysis
        };
    }

    private static void ValidateWeights(MatchingOptions options)
    {
        var sum = options.DeterministicWeight + options.AiWeight;
        if (Math.Abs(sum - 1.0) > 0.001)
        {
            throw new InvalidOperationException(
                $"Matching DeterministicWeight + AiWeight must equal 1.0 (current: {sum}).");
        }
    }

    private static string BuildBlockedExplanation(JobMatchResult deterministic, JobAiAnalysisResult? ai)
    {
        var lines = new List<string>
        {
            "Hard blocker applied — AI cannot override.",
            deterministic.BlockReason ?? "Blocked",
            string.Empty,
            $"Deterministic score: {deterministic.Score}"
        };

        if (ai is { Status: AiAnalysisStatus.Succeeded })
        {
            lines.Add($"AI fit score (ignored): {ai.FitScore}");
        }

        lines.Add(string.Empty);
        lines.Add("Decision:");
        lines.Add(nameof(MatchDecision.Skip));
        return string.Join(Environment.NewLine, lines);
    }

    private string BuildHybridExplanation(
        JobMatchResult deterministic,
        JobAiAnalysisResult ai,
        int finalScore,
        double detWeight,
        double aiWeight)
    {
        var candidateSkills = deterministic.CandidateSkillNames;
        var missing = ai.MissingSkills
            .Select(StripQualificationSuffix)
            .Where(s => !IsUnknownFactPhrase(s))
            .Where(s => !JobRequirementExtractor.CandidateHasSkill(candidateSkills, s))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (missing.Count == 0)
            missing = deterministic.MissingSkills.ToList();

        var unknown = deterministic.UnknownRequirements
            .Concat(ai.MissingSkills.Select(StripQualificationSuffix).Where(IsUnknownFactPhrase))
            .Concat(ai.Blockers.Where(b => b.Contains("not confirmed", StringComparison.OrdinalIgnoreCase) ||
                                           b.Contains("unknown", StringComparison.OrdinalIgnoreCase)))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        // Preference mismatches are not hard blockers unless deterministic blocked.
        var preferenceNotes = ai.Blockers
            .Where(b => b.Contains("location", StringComparison.OrdinalIgnoreCase) ||
                        b.Contains("preferred", StringComparison.OrdinalIgnoreCase))
            .Where(b => !deterministic.IsBlocked)
            .ToList();

        var lines = new List<string>
        {
            $"Final score: {finalScore}",
            $"Deterministic score: {deterministic.Score} (weight {detWeight:0.00})",
            $"AI fit score: {ai.FitScore} (weight {aiWeight:0.00}, confidence {ai.Confidence:0.00})",
            string.Empty,
            "AI summary:",
            ai.Summary,
            string.Empty,
            "Strong matches:"
        };

        foreach (var m in ai.StrongMatches.DefaultIfEmpty("(none)"))
        {
            lines.Add($"* {m}");
        }

        lines.Add(string.Empty);
        lines.Add("Missing skills (required by job, absent from candidate):");
        if (missing.Count == 0)
            lines.Add("* (none)");
        else
            lines.AddRange(missing.Select(m => $"* {m}"));

        lines.Add(string.Empty);
        lines.Add("Unknown candidate facts:");
        if (unknown.Count == 0)
            lines.Add("* (none)");
        else
            lines.AddRange(unknown.Select(u => $"* {u}"));

        if (!string.IsNullOrWhiteSpace(deterministic.LocationFitNote))
        {
            lines.Add(string.Empty);
            lines.Add("Location:");
            lines.Add($"* {deterministic.LocationFitNote}");
        }

        if (preferenceNotes.Count > 0)
        {
            lines.Add(string.Empty);
            lines.Add("Preference notes (not hard blockers):");
            lines.AddRange(preferenceNotes.Select(p => $"* {p}"));
        }

        var hardBlockers = ai.Blockers
            .Where(b => !preferenceNotes.Contains(b) &&
                        !b.Contains("not confirmed", StringComparison.OrdinalIgnoreCase))
            .ToList();
        if (hardBlockers.Count > 0)
        {
            lines.Add(string.Empty);
            lines.Add("AI blockers:");
            lines.AddRange(hardBlockers.Select(b => $"* {b}"));
        }

        var risks = deterministic.Risks.Concat(ai.Risks).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (risks.Count > 0)
        {
            lines.Add(string.Empty);
            lines.Add("Risks:");
            lines.AddRange(risks.Select(r => $"* {r}"));
        }

        lines.Add(string.Empty);
        lines.Add("Decision:");
        lines.Add(Decide(finalScore, false).ToString());
        return string.Join(Environment.NewLine, lines);
    }

    public static string StripQualificationSuffix(string value)
    {
        var s = value.Trim();
        foreach (var suffix in new[] { " (not listed explicitly)", " (unknown)", " (not confirmed)" })
        {
            if (s.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                s = s[..^suffix.Length].Trim();
        }

        return s;
    }

    public static bool IsUnknownFactPhrase(string value)
    {
        var v = value.ToLowerInvariant();
        return v.Contains("degree") || v.Contains("education") || v.Contains("studium") ||
               v.Contains("german") || v.Contains("deutsch") || v.Contains("language") ||
               v.Contains("not confirmed") || v.Contains("unknown");
    }
}
