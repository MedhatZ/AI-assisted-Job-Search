using FluentAssertions;
using JobAgent.Application.Automation;
using JobAgent.Application.Interfaces;
using JobAgent.Domain.Entities;
using JobAgent.Domain.Enums;
using JobAgent.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace JobAgent.Tests.Automation;

public sealed class ApplicationValidationAndDuplicateTests
{
    private static AppDbContext CreateDb()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new AppDbContext(options);
    }

    [Fact]
    public async Task ValidateBeforeRun_blocks_already_applied()
    {
        await using var db = CreateDb();
        var profile = new CandidateProfile
        {
            Id = Guid.NewGuid(),
            FullName = "A",
            CurrentTitle = "B",
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        var job = new Job
        {
            Id = Guid.NewGuid(),
            ExternalId = "1",
            Source = "mock",
            Title = "T",
            Company = "C",
            Description = "D",
            ApplicationUrl = "https://boards.greenhouse.io/x/jobs/1",
            DiscoveredAt = DateTime.UtcNow
        };
        var app = new Domain.Entities.Application
        {
            Id = Guid.NewGuid(),
            JobId = job.Id,
            CandidateProfileId = profile.Id,
            Status = ApplicationStatus.Applied,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        db.CandidateProfiles.Add(profile);
        db.Jobs.Add(job);
        db.Applications.Add(app);
        await db.SaveChangesAsync();

        var validator = new ApplicationValidationService(db);
        var result = await validator.ValidateBeforeRunAsync(app.Id);
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.Contains("already", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task ValidateBeforeRun_blocks_missing_cv_and_hard_blocker()
    {
        await using var db = CreateDb();
        var profile = new CandidateProfile
        {
            Id = Guid.NewGuid(),
            FullName = "A",
            CurrentTitle = "B",
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        var job = new Job
        {
            Id = Guid.NewGuid(),
            ExternalId = "1",
            Source = "mock",
            Title = "T",
            Company = "C",
            Description = "D",
            ApplicationUrl = "https://jobs.lever.co/x/1",
            DiscoveredAt = DateTime.UtcNow
        };
        var app = new Domain.Entities.Application
        {
            Id = Guid.NewGuid(),
            JobId = job.Id,
            CandidateProfileId = profile.Id,
            Status = ApplicationStatus.Qualified,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        db.CandidateProfiles.Add(profile);
        db.Jobs.Add(job);
        db.Applications.Add(app);
        db.JobMatches.Add(new JobMatch
        {
            Id = Guid.NewGuid(),
            JobId = job.Id,
            CandidateProfileId = profile.Id,
            Score = 90,
            DeterministicScore = 90,
            Decision = MatchDecision.Apply,
            Explanation = "x",
            MatchingSkills = [],
            MissingSkills = [],
            IsBlocked = true,
            BlockReason = "Salary below minimum",
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        var validator = new ApplicationValidationService(db);
        var result = await validator.ValidateBeforeRunAsync(app.Id);
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.Contains("Hard blocker", StringComparison.OrdinalIgnoreCase));
        result.Errors.Should().Contain(e => e.Contains("Primary CV", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task ValidateBeforeSubmit_requires_ready_status_and_no_pending_reviews()
    {
        await using var db = CreateDb();
        var profileId = Guid.NewGuid();
        var jobId = Guid.NewGuid();
        var appId = Guid.NewGuid();
        db.CandidateProfiles.Add(new CandidateProfile
        {
            Id = profileId,
            FullName = "A",
            CurrentTitle = "B",
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
            CVs =
            [
                new CV
                {
                    Id = Guid.NewGuid(),
                    CandidateProfileId = profileId,
                    FileName = "cv.pdf",
                    StorageKey = "k",
                    ContentType = "application/pdf",
                    IsPrimary = true,
                    UploadedAt = DateTime.UtcNow
                }
            ]
        });
        db.Jobs.Add(new Job
        {
            Id = jobId,
            ExternalId = "1",
            Source = "mock",
            Title = "T",
            Company = "C",
            Description = "D",
            ApplicationUrl = "https://boards.greenhouse.io/x/jobs/1",
            DiscoveredAt = DateTime.UtcNow
        });
        db.Applications.Add(new Domain.Entities.Application
        {
            Id = appId,
            JobId = jobId,
            CandidateProfileId = profileId,
            Status = ApplicationStatus.ReadyForSubmit,
            Provider = "Greenhouse",
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        });
        db.ApplicationReviewItems.Add(new ApplicationReviewItem
        {
            Id = Guid.NewGuid(),
            ApplicationId = appId,
            JobId = jobId,
            QuestionText = "Q?",
            NormalizedQuestion = "q",
            Reason = ApplicationReviewReason.UnknownQuestion,
            Status = ApplicationReviewStatus.Pending,
            CreatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        var validator = new ApplicationValidationService(db);
        var result = await validator.ValidateBeforeSubmitAsync(appId);
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.Contains("Unresolved review", StringComparison.OrdinalIgnoreCase));
    }
}
