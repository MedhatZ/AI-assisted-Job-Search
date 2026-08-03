using FluentAssertions;
using JobAgent.Application.Ai;
using JobAgent.Application.Matching;
using JobAgent.Application.Options;
using JobAgent.Domain.Enums;
using Microsoft.Extensions.Options;

namespace JobAgent.Tests.Matching;

public class HybridMatchingServiceTests
{
    private static readonly MatchingOptions Options = new()
    {
        ApplyThreshold = 85,
        ReviewThreshold = 70,
        DeterministicWeight = 0.60,
        AiWeight = 0.40
    };

    private readonly HybridMatchingService _sut = new(
        Microsoft.Extensions.Options.Options.Create(Options),
        new StubMatchingConfigurationProvider(Options));

    [Fact]
    public void Combine_HardBlocker_OverridesHighAiScore()
    {
        var deterministic = new JobMatchResult
        {
            Score = 90,
            Decision = MatchDecision.Skip,
            IsBlocked = true,
            BlockReason = "On-site conflict",
            MatchingSkills = ["C#"],
            MissingSkills = [],
            Explanation = "blocked"
        };

        var ai = new JobAiAnalysisResult
        {
            Status = AiAnalysisStatus.Succeeded,
            FitScore = 95,
            Confidence = 0.99,
            Recommendation = MatchDecision.Apply,
            Summary = "Great fit",
            StrongMatches = ["C#"]
        };

        var result = _sut.Combine(deterministic, ai);

        result.IsBlocked.Should().BeTrue();
        result.FinalScore.Should().Be(0);
        result.Decision.Should().Be(MatchDecision.Skip);
        result.AiFitScore.Should().Be(95);
    }

    [Fact]
    public void Combine_HybridWeights_ComputeFinalScore()
    {
        var deterministic = new JobMatchResult
        {
            Score = 80,
            Decision = MatchDecision.Review,
            MatchingSkills = ["C#"],
            MissingSkills = ["AWS"],
            Explanation = "det"
        };

        var ai = new JobAiAnalysisResult
        {
            Status = AiAnalysisStatus.Succeeded,
            FitScore = 90,
            Confidence = 0.8,
            Recommendation = MatchDecision.Apply,
            Summary = "Strong",
            StrongMatches = ["C#", "ASP.NET Core"],
            MissingSkills = ["AWS"]
        };

        var result = _sut.Combine(deterministic, ai);

        // 80*0.6 + 90*0.4 = 48 + 36 = 84
        result.FinalScore.Should().Be(84);
        result.Decision.Should().Be(MatchDecision.Review);
        result.DeterministicScore.Should().Be(80);
        result.AiFitScore.Should().Be(90);
    }

    [Fact]
    public void Combine_ReportedRegression_Deterministic62_Ai35_Final51()
    {
        var deterministic = new JobMatchResult { Score = 62, Decision = MatchDecision.Skip, Explanation = "det" };
        var ai = new JobAiAnalysisResult
        {
            Status = AiAnalysisStatus.Succeeded,
            FitScore = 35,
            Confidence = 0.85,
            Recommendation = MatchDecision.Skip,
            Summary = "weak"
        };

        var result = _sut.Combine(deterministic, ai);

        result.FinalScore.Should().Be(51);
        result.AiFitScore.Should().Be(35);
        result.Decision.Should().Be(MatchDecision.Skip);
    }

    [Fact]
    public void Combine_ReportedRegression_Deterministic80_Ai95_Final86_Apply()
    {
        var deterministic = new JobMatchResult { Score = 80, Decision = MatchDecision.Review, Explanation = "det" };
        var ai = new JobAiAnalysisResult
        {
            Status = AiAnalysisStatus.Succeeded,
            FitScore = 95,
            Confidence = 0.9,
            Recommendation = MatchDecision.Apply,
            Summary = "strong"
        };

        var result = _sut.Combine(deterministic, ai);

        result.FinalScore.Should().Be(86);
        result.Decision.Should().Be(MatchDecision.Apply);
    }

    [Fact]
    public void Combine_AiFailed_FallsBackToDeterministic()
    {
        var deterministic = new JobMatchResult
        {
            Score = 88,
            Decision = MatchDecision.Apply,
            MatchingSkills = ["C#"],
            MissingSkills = [],
            Explanation = "det explanation"
        };

        var ai = new JobAiAnalysisResult
        {
            Status = AiAnalysisStatus.Failed,
            ErrorMessage = "timeout",
            FitScore = 0,
            Recommendation = MatchDecision.Skip,
            Summary = "failed"
        };

        var result = _sut.Combine(deterministic, ai);

        result.FinalScore.Should().Be(88);
        result.Decision.Should().Be(MatchDecision.Apply);
        result.AiFitScore.Should().BeNull();
        result.Explanation.Should().Contain("AI analysis failed");
    }

    [Fact]
    public void Combine_AiDisabledNull_UsesDeterministicOnly()
    {
        var deterministic = new JobMatchResult
        {
            Score = 72,
            Decision = MatchDecision.Review,
            MatchingSkills = [],
            MissingSkills = [],
            Explanation = "only det"
        };

        var result = _sut.Combine(deterministic, null);

        result.FinalScore.Should().Be(72);
        result.Decision.Should().Be(MatchDecision.Review);
        result.AiFitScore.Should().BeNull();
    }

    [Theory]
    [InlineData(85, MatchDecision.Apply)]
    [InlineData(84, MatchDecision.Review)]
    [InlineData(70, MatchDecision.Review)]
    [InlineData(69, MatchDecision.Skip)]
    public void Decide_UsesThresholds(int score, MatchDecision expected)
    {
        _sut.Decide(score, false).Should().Be(expected);
        _sut.Decide(score, true).Should().Be(MatchDecision.Skip);
    }
}
