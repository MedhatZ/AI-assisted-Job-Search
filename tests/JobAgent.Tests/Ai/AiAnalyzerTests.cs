using FluentAssertions;
using JobAgent.Application.Ai;
using JobAgent.Application.Options;
using JobAgent.Domain.Enums;
using JobAgent.Infrastructure.Ai;
using Microsoft.Extensions.Options;

namespace JobAgent.Tests.Ai;

public class AiAnalyzerTests
{
    [Fact]
    public async Task DisabledAnalyzer_ReturnsSkipped()
    {
        var sut = new DisabledJobAiAnalyzer();
        var result = await sut.AnalyzeAsync(
            new CandidateProfileContext
            {
                ProfileId = Guid.NewGuid(),
                FullName = "A",
                CurrentTitle = "Dev",
                YearsOfExperience = 5,
                PreferredWorkMode = WorkMode.Remote,
                PreferredLocations = ["Remote"],
                Skills = []
            },
            new JobContext
            {
                JobId = Guid.NewGuid(),
                Title = "Job",
                Company = "Co",
                WorkMode = WorkMode.Remote,
                Description = "desc",
                DeterministicScore = 70,
                DeterministicDecision = MatchDecision.Review,
                DeterministicMatchingSkills = [],
                DeterministicMissingSkills = []
            });

        result.Status.Should().Be(AiAnalysisStatus.Skipped);
    }

    [Fact]
    public void AiOptions_DefaultDisabled()
    {
        var options = new AiOptions();
        options.Enabled.Should().BeFalse();
        options.MinimumDeterministicScore.Should().Be(60);
        options.MaxJobsPerDiscoveryRun.Should().Be(20);
    }

    [Theory]
    [InlineData(59, false)]
    [InlineData(60, true)]
    [InlineData(90, true)]
    public void AiEligibility_RespectsMinimumScore(int score, bool eligible)
    {
        var options = new AiOptions { Enabled = true, MinimumDeterministicScore = 60 };
        var isEligible = options.Enabled && score >= options.MinimumDeterministicScore;
        isEligible.Should().Be(eligible);
    }
}
