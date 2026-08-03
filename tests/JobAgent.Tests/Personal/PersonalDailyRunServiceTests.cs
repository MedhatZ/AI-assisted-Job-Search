using FluentAssertions;
using JobAgent.Application.Automation;
using JobAgent.Application.DTOs;
using JobAgent.Application.Interfaces;
using JobAgent.Application.Options;
using JobAgent.Application.Personal;
using JobAgent.Application.Services;
using JobAgent.Domain.Entities;
using JobAgent.Domain.Enums;
using JobAgent.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using ApplicationEntity = JobAgent.Domain.Entities.Application;

namespace JobAgent.Tests.Personal;

public sealed class PersonalDailyRunServiceTests
{
    private static AppDbContext CreateDb()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new AppDbContext(options);
    }

    [Fact]
    public async Task SelectTopJobs_FiltersBySourceRelevanceDecisionAndScore()
    {
        await using var db = CreateDb();
        var profile = SeedProfile(db);
        SeedJobWithMatch(db, profile.Id, "Jobicy", MatchDecision.Review, 80, JobCandidateRelevance.Relevant);
        SeedJobWithMatch(db, profile.Id, "Arbeitsagentur", MatchDecision.Apply, 90, JobCandidateRelevance.Relevant);
        SeedJobWithMatch(db, profile.Id, "Greenhouse", MatchDecision.Apply, 95, JobCandidateRelevance.Relevant);
        SeedJobWithMatch(db, profile.Id, "Jobicy", MatchDecision.Skip, 99, JobCandidateRelevance.Relevant);
        SeedJobWithMatch(db, profile.Id, "Jobicy", MatchDecision.Review, 40, JobCandidateRelevance.Relevant);
        SeedJobWithMatch(db, profile.Id, "Jobicy", MatchDecision.Review, 75, JobCandidateRelevance.Irrelevant);

        var sut = CreateService(db, new PersonalModeOptions { TopJobsCount = 10, MinFinalScore = 55 });

        var top = await sut.SelectTopJobsAsync(profile.Id, CancellationToken.None);

        top.Should().HaveCount(2);
        top[0].Job.Source.Should().Be("Arbeitsagentur");
        top[0].Match.Score.Should().Be(90);
        top[1].Job.Source.Should().Be("Jobicy");
    }

    [Fact]
    public void ResolveDryRunStatus_MapsApplicationStates()
    {
        var job = new Job { ApplicationUrl = "https://example.com/apply" };
        PersonalDailyRunService.ResolveDryRunStatus(job, null, automationEnabled: true)
            .Should().Be("NotStarted");

        PersonalDailyRunService.ResolveDryRunStatus(
                job,
                new ApplicationEntity { Status = ApplicationStatus.ReadyForSubmit },
                automationEnabled: true)
            .Should().Be("ReadyForSubmit");

        PersonalDailyRunService.ResolveDryRunStatus(
                new Job { ApplicationUrl = null },
                null,
                automationEnabled: true)
            .Should().Be("NotAutomatable");
    }

    [Fact]
    public async Task RunAsync_DoesNotCallSubmit_OnlyDryRun()
    {
        await using var db = CreateDb();
        var profile = SeedProfile(db);
        var cv = SeedPrimaryCv(db, profile.Id);
        var (job, _) = SeedJobWithMatch(db, profile.Id, "Arbeitsagentur", MatchDecision.Review, 82,
            JobCandidateRelevance.Relevant, "https://www.arbeitsagentur.de/jobsuche/jobdetail/123");

        var discovery = new StubDiscovery();
        var applications = new TrackingJobApplicationService(db, profile.Id);
        var sut = CreateService(db, new PersonalModeOptions { DryRunBudgetPerDay = 3 }, discovery, applications);

        var result = await sut.RunAsync();

        result.Summary.Should().Contain(PersonalDailyRunService.RunSummaryPrefix);
        result.DryRunsAttempted.Should().Be(1);
        applications.PrepareCount.Should().Be(1);
        applications.RunCount.Should().Be(1);
        applications.SubmitCount.Should().Be(0);
        applications.LastDryRun.Should().BeTrue();

        var actionTypes = await db.DailyActionItems.Select(a => a.Type).ToListAsync();
        actionTypes.Should().Contain(DailyActionType.ReviewJob);
        actionTypes.Should().Contain(DailyActionType.ReadyForSubmit);

        var app = await db.Applications.SingleAsync(a => a.JobId == job.Id);
        app.SelectedCvId.Should().Be(cv.Id);
    }

    [Fact]
    public async Task RunAsync_ArbeitsagenturJob_ReturnsNeedsReviewOutcome()
    {
        await using var db = CreateDb();
        var profile = SeedProfile(db);
        SeedPrimaryCv(db, profile.Id);
        SeedJobWithMatch(db, profile.Id, "Arbeitsagentur", MatchDecision.Review, 78,
            JobCandidateRelevance.Relevant, "https://www.arbeitsagentur.de/jobsuche/jobdetail/456");

        var applications = new TrackingJobApplicationService(db, profile.Id)
        {
            RunOutcome = ApplicationAutomationOutcome.NeedsReview,
            RunMessage = "Generic provider requires manual navigation"
        };
        var sut = CreateService(db, new PersonalModeOptions(), new StubDiscovery(), applications);

        var result = await sut.RunAsync();

        result.DryRunsAttempted.Should().Be(1);
        result.DryRunsReady.Should().Be(0);
        applications.RunCount.Should().Be(1);
        applications.SubmitCount.Should().Be(0);

        var manualAction = await db.DailyActionItems
            .FirstOrDefaultAsync(a => a.Title.StartsWith("Manual apply"));
        manualAction.Should().NotBeNull();
        manualAction!.Reason.Should().Contain("manual");
    }

    [Fact]
    public async Task RunAsync_RespectsDryRunBudget()
    {
        await using var db = CreateDb();
        var profile = SeedProfile(db);
        SeedPrimaryCv(db, profile.Id);
        for (var i = 0; i < 5; i++)
        {
            SeedJobWithMatch(db, profile.Id, "Jobicy", MatchDecision.Review, 90 - i,
                JobCandidateRelevance.Relevant, $"https://boards.greenhouse.io/acme/jobs/{i}");
        }

        var applications = new TrackingJobApplicationService(db, profile.Id);
        var sut = CreateService(db, new PersonalModeOptions { DryRunBudgetPerDay = 2, TopJobsCount = 5 },
            new StubDiscovery(), applications);

        var result = await sut.RunAsync();

        result.DryRunsAttempted.Should().Be(2);
        applications.RunCount.Should().Be(2);
    }

    [Fact]
    public async Task GetToday_ReturnsReadinessAndTopJobs()
    {
        await using var db = CreateDb();
        var profile = SeedProfile(db);
        SeedPrimaryCv(db, profile.Id);
        db.JobSearchProfiles.Add(new JobSearchProfile
        {
            Id = Guid.NewGuid(),
            Name = ".NET",
            Enabled = true,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        });
        SeedJobWithMatch(db, profile.Id, "Jobicy", MatchDecision.Review, 77, JobCandidateRelevance.Relevant);
        await db.SaveChangesAsync();

        var sut = CreateService(db, new PersonalModeOptions());
        var today = await sut.GetTodayAsync();

        today.Readiness.Should().Contain(r => r.Key == "primary-cv" && r.Ready);
        today.TopJobs.Should().ContainSingle();
        today.IsReadyToApply.Should().BeFalse();
    }

    private static PersonalDailyRunService CreateService(
        AppDbContext db,
        PersonalModeOptions personalOptions,
        IJobDiscoveryService? discovery = null,
        IJobApplicationService? applications = null)
    {
        return new PersonalDailyRunService(
            db,
            discovery ?? new StubDiscovery(),
            applications ?? new TrackingJobApplicationService(db),
            Options.Create(personalOptions),
            Options.Create(new ApplicationAutomationOptions { Enabled = true, DryRunByDefault = true }),
            NullLogger<PersonalDailyRunService>.Instance);
    }

    private static CandidateProfile SeedProfile(AppDbContext db)
    {
        var profile = new CandidateProfile
        {
            Id = Guid.NewGuid(),
            FullName = "Test User",
            CurrentTitle = ".NET Developer",
            YearsOfExperience = 10,
            PreferredWorkMode = WorkMode.Remote,
            PreferredLocations = ["Germany", "Remote"],
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        db.CandidateProfiles.Add(profile);
        db.SaveChanges();
        return profile;
    }

    private static CV SeedPrimaryCv(AppDbContext db, Guid profileId)
    {
        var cv = new CV
        {
            Id = Guid.NewGuid(),
            CandidateProfileId = profileId,
            FileName = "cv.pdf",
            ContentType = "application/pdf",
            FileSizeBytes = 1000,
            StorageKey = "cv.pdf",
            IsPrimary = true,
            UploadedAt = DateTime.UtcNow
        };
        db.CVs.Add(cv);
        db.SaveChanges();
        return cv;
    }

    private static (Job Job, JobMatch Match) SeedJobWithMatch(
        AppDbContext db,
        Guid profileId,
        string source,
        MatchDecision decision,
        int score,
        JobCandidateRelevance relevance,
        string? applicationUrl = "https://example.com/apply")
    {
        var job = new Job
        {
            Id = Guid.NewGuid(),
            Title = $"{source} Developer",
            Company = "Acme",
            Source = source,
            ApplicationUrl = applicationUrl,
            DiscoveredAt = DateTime.UtcNow,
            FirstSeenAt = DateTime.UtcNow,
            AvailabilityStatus = JobAvailabilityStatus.Open,
            WorkMode = WorkMode.Remote
        };
        var match = new JobMatch
        {
            Id = Guid.NewGuid(),
            JobId = job.Id,
            CandidateProfileId = profileId,
            Score = score,
            Decision = decision,
            Relevance = relevance,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        db.Jobs.Add(job);
        db.JobMatches.Add(match);
        db.SaveChanges();
        return (job, match);
    }

    private sealed class StubDiscovery : IJobDiscoveryService
    {
        public Task<DiscoverJobsSummaryDto> DiscoverAsync(CancellationToken cancellationToken = default) =>
            DiscoverAsync(DiscoveryTrigger.Manual, cancellationToken);

        public Task<DiscoverJobsSummaryDto> DiscoverAsync(DiscoveryTrigger triggeredBy, CancellationToken cancellationToken = default) =>
            Task.FromResult(new DiscoverJobsSummaryDto(10, 2, 0, 1, 3, 6, 4, 6, 0));

        public Task<DiscoverJobsSummaryDto> DiscoverAsync(
            JobAgent.Application.JobSources.JobSearchCriteria criteria,
            DiscoveryTrigger triggeredBy,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new DiscoverJobsSummaryDto(5, 1, 0, 0, 1, 4, 1, 4, 0));

        public Task<JobAiAnalysisDto> AnalyzeJobAsync(Guid jobId, CancellationToken cancellationToken = default) =>
            throw new NotImplementedException();
    }

    private sealed class TrackingJobApplicationService : IJobApplicationService
    {
        private readonly AppDbContext _db;
        private readonly Guid _profileId;

        public TrackingJobApplicationService(AppDbContext db, Guid? profileId = null)
        {
            _db = db;
            _profileId = profileId ?? Guid.Empty;
        }

        public int PrepareCount { get; private set; }
        public int RunCount { get; private set; }
        public int SubmitCount { get; private set; }
        public bool? LastDryRun { get; private set; }
        public ApplicationAutomationOutcome RunOutcome { get; set; } = ApplicationAutomationOutcome.ReadyForSubmit;
        public string? RunMessage { get; set; }

        public async Task<ApplicationDetailDto> PrepareAsync(Guid jobId, CancellationToken cancellationToken = default)
        {
            PrepareCount++;
            var cv = await _db.CVs.FirstAsync(c => c.CandidateProfileId == _profileId && c.IsPrimary, cancellationToken);
            var app = await _db.Applications.FirstOrDefaultAsync(a => a.JobId == jobId && a.CandidateProfileId == _profileId, cancellationToken);
            if (app is null)
            {
                app = new ApplicationEntity
                {
                    Id = Guid.NewGuid(),
                    JobId = jobId,
                    CandidateProfileId = _profileId,
                    Status = ApplicationStatus.Qualified,
                    SelectedCvId = cv.Id,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow
                };
                _db.Applications.Add(app);
                await _db.SaveChangesAsync(cancellationToken);
            }

            return new ApplicationDetailDto(
                app.Id,
                jobId,
                app.Status,
                app.CreatedAt,
                app.UpdatedAt,
                "Generic",
                cv.Id,
                cv.FileName,
                null,
                null,
                null,
                null,
                null,
                "Title",
                "Company",
                "Arbeitsagentur",
                "https://example.com",
                80,
                null,
                null,
                MatchDecision.Review,
                null,
                [],
                [],
                false,
                [],
                []);
        }

        public Task<ApplicationDetailDto> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
            throw new NotImplementedException();

        public Task<ApplicationAutomationResultDto> RunAsync(Guid id, bool? dryRun, CancellationToken cancellationToken = default)
        {
            RunCount++;
            LastDryRun = dryRun;
            return Task.FromResult(new ApplicationAutomationResultDto(
                id,
                RunOutcome,
                "Generic",
                null,
                RunMessage,
                null,
                null,
                [],
                [],
                new Dictionary<string, string>()));
        }

        public Task<ApplicationAutomationResultDto> ResumeAsync(Guid id, CancellationToken cancellationToken = default) =>
            throw new NotImplementedException();

        public Task<ApplicationAutomationResultDto> SubmitAsync(Guid id, CancellationToken cancellationToken = default)
        {
            SubmitCount++;
            throw new NotImplementedException();
        }

        public Task<ApplicationDetailDto> SkipAsync(Guid id, CancellationToken cancellationToken = default) =>
            throw new NotImplementedException();

        public Task<IReadOnlyList<ApplicationAutomationRunDto>> ListRunsAsync(Guid applicationId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ApplicationAutomationRunDto>>([]);

        public Task<IReadOnlyList<ApplicationReviewItemDto>> ListReviewItemsAsync(Guid applicationId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ApplicationReviewItemDto>>([]);

        public Task<Stream> OpenArtifactAsync(Guid applicationId, string storageKey, CancellationToken cancellationToken = default) =>
            throw new NotImplementedException();
    }
}
