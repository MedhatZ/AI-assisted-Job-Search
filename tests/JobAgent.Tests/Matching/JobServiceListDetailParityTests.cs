using FluentAssertions;
using JobAgent.Application.DTOs;
using JobAgent.Application.Matching;
using JobAgent.Application.Options;
using JobAgent.Application.Services;
using JobAgent.Domain.Entities;
using JobAgent.Domain.Enums;
using JobAgent.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace JobAgent.Tests.Matching;

public sealed class JobServiceListDetailParityTests
{
    private static readonly MatchingOptions Matching = new()
    {
        ApplyThreshold = 85,
        ReviewThreshold = 70,
        DeterministicWeight = 0.60,
        AiWeight = 0.40
    };

    private static AppDbContext CreateDb()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new AppDbContext(options);
    }

    [Fact]
    public async Task ListAndDetail_ReturnIdenticalHybridScores_AfterAiAnalysisPersisted()
    {
        await using var db = CreateDb();
        var profileId = Guid.NewGuid();
        var jobId = Guid.NewGuid();
        var analysisId = Guid.NewGuid();

        db.CandidateProfiles.Add(new CandidateProfile
        {
            Id = profileId,
            FullName = "Alex",
            CurrentTitle = ".NET Developer",
            YearsOfExperience = 8,
            PreferredWorkMode = WorkMode.Remote,
            PreferredLocations = ["Remote"],
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        });

        db.Jobs.Add(new Job
        {
            Id = jobId,
            ExternalId = "nr-query-lang",
            Source = "Greenhouse",
            Title = "Software Engineer - Query Language",
            Company = "New Relic",
            WorkMode = WorkMode.Remote,
            Description = "C# backend role",
            DiscoveredAt = DateTime.UtcNow,
            LastSeenAt = DateTime.UtcNow,
            ContentHash = "hash"
        });

        db.JobMatches.Add(new JobMatch
        {
            Id = Guid.NewGuid(),
            JobId = jobId,
            CandidateProfileId = profileId,
            Score = 56,
            DeterministicScore = 68,
            AiFitScore = 38,
            AiConfidence = 0.78,
            Decision = MatchDecision.Skip,
            Explanation = "hybrid",
            Relevance = JobCandidateRelevance.Relevant,
            LatestAiAnalysisId = analysisId,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        });

        db.JobAiAnalyses.Add(new JobAiAnalysis
        {
            Id = analysisId,
            JobId = jobId,
            CandidateProfileId = profileId,
            Provider = "OpenAI",
            Model = "test",
            FitScore = 38,
            Recommendation = MatchDecision.Skip,
            Summary = "stored",
            Confidence = 0.78,
            Status = AiAnalysisStatus.Succeeded,
            CreatedAt = DateTime.UtcNow
        });

        await db.SaveChangesAsync();

        var hybridMatching = new HybridMatchingService(Options.Create(Matching), new StubMatchingConfigurationProvider(Matching));
        var hybridService = new JobMatchHybridService(hybridMatching, db);
        var jobService = new JobService(
            db,
            new JobMatchingService(Options.Create(Matching), new StubMatchingConfigurationProvider(Matching)),
            hybridService,
            hybridMatching);

        var list = await jobService.ListAsync(new JobQuery(
            Search: "Query Language",
            Relevance: JobRelevanceFilter.All,
            Page: 1,
            PageSize: 20));

        var row = list.Items.Single(j => j.Id == jobId);
        row.MatchScore.Should().Be(56);
        row.DeterministicScore.Should().Be(68);
        row.AiFitScore.Should().Be(38);
        row.Decision.Should().Be(MatchDecision.Skip);
        row.HasAiAnalysis.Should().BeTrue();

        var detail = await jobService.GetByIdAsync(jobId);
        detail.Should().NotBeNull();
        detail!.Match!.Score.Should().Be(row.MatchScore);
        detail.Match.DeterministicScore.Should().Be(row.DeterministicScore);
        detail.Match.AiFitScore.Should().Be(row.AiFitScore);
        detail.Match.Decision.Should().Be(row.Decision);
        detail.AiAnalysis!.FitScore.Should().Be(38);
    }

    [Fact]
    public async Task List_ReturnsSingleRow_PerJob_WhenOnlyOneProfileMatchExists()
    {
        await using var db = CreateDb();
        var profileId = Guid.NewGuid();
        var jobId = Guid.NewGuid();

        db.CandidateProfiles.Add(new CandidateProfile
        {
            Id = profileId,
            FullName = "Alex",
            CurrentTitle = "Dev",
            YearsOfExperience = 5,
            PreferredWorkMode = WorkMode.Remote,
            PreferredLocations = ["Remote"],
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        });

        db.Jobs.Add(new Job
        {
            Id = jobId,
            ExternalId = "x",
            Source = "Greenhouse",
            Title = "Engineer",
            Company = "Acme",
            WorkMode = WorkMode.Remote,
            Description = "desc",
            DiscoveredAt = DateTime.UtcNow,
            LastSeenAt = DateTime.UtcNow,
            ContentHash = "hash"
        });

        db.JobMatches.Add(new JobMatch
        {
            Id = Guid.NewGuid(),
            JobId = jobId,
            CandidateProfileId = profileId,
            Score = 56,
            DeterministicScore = 68,
            AiFitScore = 38,
            Decision = MatchDecision.Skip,
            Explanation = "hybrid",
            Relevance = JobCandidateRelevance.Relevant,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        });

        await db.SaveChangesAsync();

        var hybridMatching = new HybridMatchingService(Options.Create(Matching), new StubMatchingConfigurationProvider(Matching));
        var jobService = new JobService(
            db,
            new JobMatchingService(Options.Create(Matching), new StubMatchingConfigurationProvider(Matching)),
            new JobMatchHybridService(hybridMatching, db),
            hybridMatching);

        var list = await jobService.ListAsync(new JobQuery(Relevance: JobRelevanceFilter.All, Page: 1, PageSize: 20));
        list.Items.Count(j => j.Id == jobId).Should().Be(1);
    }
}
