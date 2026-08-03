using FluentAssertions;
using JobAgent.Application.Matching;
using JobAgent.Application.Options;
using JobAgent.Application.Services;
using JobAgent.Domain.Entities;
using JobAgent.Domain.Enums;
using JobAgent.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace JobAgent.Tests.Matching;

public sealed class JobMatchHybridFlowTests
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

    private static (CandidateProfile profile, Job job, JobMatch match) SeedScenario(
        AppDbContext db,
        int deterministicScore = 62,
        int? aiFitScore = null,
        Guid? latestAiAnalysisId = null)
    {
        var profileId = Guid.NewGuid();
        var jobId = Guid.NewGuid();
        var skill = new Skill
        {
            Id = Guid.NewGuid(),
            Name = "C#",
            NormalizedName = "csharp"
        };

        var profile = new CandidateProfile
        {
            Id = profileId,
            FullName = "Alex",
            CurrentTitle = ".NET Developer",
            YearsOfExperience = 8,
            PreferredWorkMode = WorkMode.Remote,
            PreferredLocations = ["Remote"],
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
            Skills =
            [
                new CandidateSkill
                {
                    CandidateProfileId = profileId,
                    SkillId = skill.Id,
                    Skill = skill,
                    IsCore = true,
                    YearsOfExperience = 6,
                    ProficiencyLevel = ProficiencyLevel.Expert
                }
            ]
        };

        var job = new Job
        {
            Id = jobId,
            ExternalId = "ext-1",
            Source = "Mock",
            Title = "Senior .NET Engineer",
            Company = "Acme",
            WorkMode = WorkMode.Remote,
            Description = "C# ASP.NET Core backend engineer role.",
            DiscoveredAt = DateTime.UtcNow,
            LastSeenAt = DateTime.UtcNow,
            ContentHash = "hash"
        };

        var match = new JobMatch
        {
            Id = Guid.NewGuid(),
            JobId = jobId,
            CandidateProfileId = profileId,
            Score = aiFitScore is null ? deterministicScore : 999,
            DeterministicScore = deterministicScore,
            AiFitScore = aiFitScore,
            Decision = MatchDecision.Skip,
            Explanation = "seed",
            Relevance = JobCandidateRelevance.Relevant,
            LatestAiAnalysisId = latestAiAnalysisId,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        db.Skills.Add(skill);
        db.CandidateProfiles.Add(profile);
        db.Jobs.Add(job);
        db.JobMatches.Add(match);
        db.SaveChanges();
        return (profile, job, match);
    }

    private static JobMatchHybridService CreateHybridService(AppDbContext db) =>
        new(new HybridMatchingService(Options.Create(Matching), new StubMatchingConfigurationProvider(Matching)), db);

    private sealed class FixedJobMatchingService(JobMatchResult result) : IJobMatchingService
    {
        public Task<JobMatchResult> EvaluateAsync(
            CandidateProfile profile,
            Job job,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(result);
    }

    private static FixedJobMatchingService FixedMatching(int score) =>
        new(new JobMatchResult
        {
            Score = score,
            Decision = MatchDecision.Skip,
            Explanation = "fixed",
            MatchingSkills = ["C#"],
            MissingSkills = []
        });

    [Fact]
    public async Task RepairStaleMatches_RecalculatesHybridFromStoredAnalysis()
    {
        await using var db = CreateDb();
        var (profile, job, match) = SeedScenario(db, deterministicScore: 62, aiFitScore: null);

        var analysis = new JobAiAnalysis
        {
            Id = Guid.NewGuid(),
            JobId = job.Id,
            CandidateProfileId = profile.Id,
            Provider = "OpenAI",
            Model = "test",
            FitScore = 35,
            Recommendation = MatchDecision.Skip,
            Summary = "stored",
            Confidence = 0.85,
            Status = AiAnalysisStatus.Succeeded,
            CreatedAt = DateTime.UtcNow
        };
        db.JobAiAnalyses.Add(analysis);
        await db.SaveChangesAsync();

        var repair = new JobMatchAiHybridRepairService(
            db,
            FixedMatching(62),
            CreateHybridService(db),
            NullLogger<JobMatchAiHybridRepairService>.Instance);

        var summary = await repair.RepairStaleMatchesAsync();

        summary.Repaired.Should().Be(1);
        var updated = await db.JobMatches.SingleAsync(m => m.Id == match.Id);
        updated.AiFitScore.Should().Be(35);
        updated.AiConfidence.Should().Be(0.85);
        updated.LatestAiAnalysisId.Should().Be(analysis.Id);
        updated.Score.Should().Be(51);
        updated.Decision.Should().Be(MatchDecision.Skip);
    }

    [Fact]
    public async Task RelevanceReevaluate_PreservesStoredAiHybridScores()
    {
        await using var db = CreateDb();
        var (profile, job, match) = SeedScenario(db, deterministicScore: 62, aiFitScore: null);

        var analysis = new JobAiAnalysis
        {
            Id = Guid.NewGuid(),
            JobId = job.Id,
            CandidateProfileId = profile.Id,
            Provider = "OpenAI",
            Model = "test",
            FitScore = 35,
            Recommendation = MatchDecision.Skip,
            Summary = "stored",
            Confidence = 0.85,
            Status = AiAnalysisStatus.Succeeded,
            CreatedAt = DateTime.UtcNow
        };
        db.JobAiAnalyses.Add(analysis);
        match.LatestAiAnalysisId = analysis.Id;
        await db.SaveChangesAsync();

        var relevance = new JobRelevanceService(
            db,
            new JobRelevanceEvaluator(),
            FixedMatching(62),
            CreateHybridService(db),
            NullLogger<JobRelevanceService>.Instance);

        await relevance.ReevaluateAllAsync();

        var updated = await db.JobMatches.SingleAsync(m => m.Id == match.Id);
        updated.AiFitScore.Should().Be(35);
        updated.Score.Should().Be(51);
        updated.LatestAiAnalysisId.Should().Be(analysis.Id);
    }

    [Fact]
    public async Task Repair_DoesNotOverrideManualDecision()
    {
        await using var db = CreateDb();
        var (_, job, match) = SeedScenario(db, deterministicScore: 62, aiFitScore: null);
        match.IsManualOverride = true;
        match.Decision = MatchDecision.Apply;
        match.Score = 99;
        await db.SaveChangesAsync();

        var analysis = new JobAiAnalysis
        {
            Id = Guid.NewGuid(),
            JobId = job.Id,
            CandidateProfileId = match.CandidateProfileId,
            Provider = "OpenAI",
            Model = "test",
            FitScore = 35,
            Recommendation = MatchDecision.Skip,
            Summary = "stored",
            Confidence = 0.85,
            Status = AiAnalysisStatus.Succeeded,
            CreatedAt = DateTime.UtcNow
        };
        db.JobAiAnalyses.Add(analysis);
        await db.SaveChangesAsync();

        var repair = new JobMatchAiHybridRepairService(
            db,
            FixedMatching(62),
            CreateHybridService(db),
            NullLogger<JobMatchAiHybridRepairService>.Instance);

        var summary = await repair.RepairStaleMatchesAsync();

        summary.SkippedManualOverride.Should().Be(1);
        summary.Repaired.Should().Be(0);
        var updated = await db.JobMatches.SingleAsync(m => m.Id == match.Id);
        updated.Decision.Should().Be(MatchDecision.Apply);
        updated.Score.Should().Be(99);
        updated.AiFitScore.Should().BeNull();
    }
}
