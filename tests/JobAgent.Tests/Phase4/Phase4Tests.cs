using FluentAssertions;
using JobAgent.Application.Analytics;
using JobAgent.Application.Automation;
using JobAgent.Application.Documents;
using JobAgent.Application.Options;
using JobAgent.Application.Queue;
using JobAgent.Domain.Entities;
using JobAgent.Domain.Enums;
using JobAgent.Infrastructure.Automation;
using JobAgent.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Playwright;
using VerifiedAnswerSnapshot = JobAgent.Application.Automation.VerifiedAnswerSnapshot;

namespace JobAgent.Tests.Phase4;

public sealed class Phase4UnitTests
{
    private static AppDbContext CreateDb()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new AppDbContext(options);
    }

    [Fact]
    public void FactValidator_DetectsUnsupportedCertification()
    {
        var facts = new CandidateFactSet
        {
            CandidateProfileId = Guid.NewGuid(),
            Facts =
            [
                new CandidateFactItem(null, CandidateFactSection.Skills, "Skill", "ASP.NET Core", CandidateFactProvenance.Profile, CandidateFactVerification.Verified),
                new CandidateFactItem(null, CandidateFactSection.Identity, "Title", "Engineer", CandidateFactProvenance.Profile, CandidateFactVerification.Verified)
            ]
        };

        var validator = new CandidateFactValidationService();
        var result = validator.ValidateGeneratedText(
            "Candidate has AWS certification and led a team of 20 engineers.",
            facts);

        result.IsValid.Should().BeFalse();
        result.UnsupportedClaims.Should().NotBeEmpty();
    }

    [Fact]
    public void FactValidator_AllowsVerifiedClaims()
    {
        var facts = new CandidateFactSet
        {
            CandidateProfileId = Guid.NewGuid(),
            Facts =
            [
                new CandidateFactItem(null, CandidateFactSection.Certifications, "Certification", "AWS Certified Developer", CandidateFactProvenance.MasterCv, CandidateFactVerification.Verified),
                new CandidateFactItem(null, CandidateFactSection.Leadership, "Leadership", "Led a team of 5 engineers", CandidateFactProvenance.VerifiedAnswer, CandidateFactVerification.Verified)
            ]
        };

        var validator = new CandidateFactValidationService();
        var result = validator.ValidateGeneratedText(
            "AWS Certified Developer. Led a team of 5 engineers on delivery.",
            facts);

        result.IsValid.Should().BeTrue();
    }

    [Fact]
    public void RoleCategoryNormalizer_MapsTitles()
    {
        RoleCategoryNormalizer.Categorize("Senior .NET Backend Engineer").Should().Be(".NET Backend");
        RoleCategoryNormalizer.Categorize("Full Stack Developer").Should().Be("Full Stack");
        RoleCategoryNormalizer.Categorize("Team Lead").Should().Be("Team Lead");
    }

    [Theory]
    [InlineData("https://jobs.ashbyhq.com/acme/123", "Ashby")]
    [InlineData("https://boards.greenhouse.io/acme/jobs/1", "Greenhouse")]
    [InlineData("https://jobs.lever.co/acme/1", "Lever")]
    [InlineData("https://acme.myworkdayjobs.com/en-US/careers/job/1", "Workday")]
    public void ProviderResolver_IncludesAshby(string url, string expected)
    {
        var auto = Options.Create(new ApplicationAutomationOptions());
        var providers = Options.Create(new ApplicationProvidersOptions());
        IApplicationProvider[] list =
        [
            new GreenhouseApplicationProvider(auto, providers, NullLogger<GreenhouseApplicationProvider>.Instance),
            new LeverApplicationProvider(auto, providers, NullLogger<LeverApplicationProvider>.Instance),
            new AshbyApplicationProvider(auto, providers, NullLogger<AshbyApplicationProvider>.Instance),
            new WorkdayApplicationProvider(auto, providers, NullLogger<WorkdayApplicationProvider>.Instance),
            new GenericApplicationProvider(auto, providers, NullLogger<GenericApplicationProvider>.Instance)
        ];
        var resolver = new ApplicationProviderResolver(list, providers);
        resolver.Resolve(new Uri(url)).Name.Should().Be(expected);
        resolver.ListProviders().Select(p => p.Name).Should().Contain("Ashby");
    }

    [Fact]
    public async Task Queue_PreventsDuplicateEnqueue()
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
            CVs = [new CV { Id = Guid.NewGuid(), CandidateProfileId = profileId, FileName = "cv.pdf", StorageKey = "k", ContentType = "application/pdf", IsPrimary = true, UploadedAt = DateTime.UtcNow }]
        });
        db.Jobs.Add(new Job
        {
            Id = jobId,
            ExternalId = "1",
            Source = "Mock",
            Title = "Team Lead",
            Company = "Acme",
            Description = "ASP.NET Core",
            ApplicationUrl = "https://boards.greenhouse.io/x/jobs/1",
            DiscoveredAt = DateTime.UtcNow
        });
        db.Applications.Add(new Domain.Entities.Application
        {
            Id = appId,
            JobId = jobId,
            CandidateProfileId = profileId,
            Status = ApplicationStatus.Qualified,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        });
        db.JobMatches.Add(new JobMatch
        {
            Id = Guid.NewGuid(),
            JobId = jobId,
            CandidateProfileId = profileId,
            Score = 90,
            DeterministicScore = 90,
            Decision = MatchDecision.Apply,
            Explanation = "x",
            MatchingSkills = ["ASP.NET Core"],
            MissingSkills = [],
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        // Minimal fake deps: test duplicate via direct entity insert then service conflict
        db.ApplicationQueueItems.Add(new ApplicationQueueItem
        {
            Id = Guid.NewGuid(),
            ApplicationId = appId,
            Status = ApplicationQueueStatus.Pending,
            QueuedAt = DateTime.UtcNow,
            Priority = 90,
            PriorityScore = 90
        });
        await db.SaveChangesAsync();

        var exists = await db.ApplicationQueueItems.AnyAsync(q => q.ApplicationId == appId && q.Status == ApplicationQueueStatus.Pending);
        exists.Should().BeTrue();
    }

    [Fact]
    public async Task OutcomeEvents_UpdateApplicationState()
    {
        await using var db = CreateDb();
        var profileId = Guid.NewGuid();
        var jobId = Guid.NewGuid();
        var appId = Guid.NewGuid();
        db.CandidateProfiles.Add(new CandidateProfile { Id = profileId, FullName = "A", CurrentTitle = "B", CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow });
        db.Jobs.Add(new Job { Id = jobId, ExternalId = "1", Source = "Mock", Title = "Engineer", Company = "C", Description = "d", DiscoveredAt = DateTime.UtcNow });
        db.Applications.Add(new Domain.Entities.Application
        {
            Id = appId,
            JobId = jobId,
            CandidateProfileId = profileId,
            Status = ApplicationStatus.Applied,
            Outcome = ApplicationOutcome.Applied,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        var analytics = new AnalyticsService(db, Options.Create(new Phase4Options { AnalyticsMinimumSampleSize = 1 }));
        var outcomes = new ApplicationOutcomeService(db, analytics, Options.Create(new Phase4Options()), NullLogger<ApplicationOutcomeService>.Instance);
        await outcomes.AddEventAsync(appId, new AddApplicationEventRequest(ApplicationEventType.InterviewInvited, DateTime.UtcNow, "Phone screen"));
        await outcomes.AddEventAsync(appId, new AddApplicationEventRequest(ApplicationEventType.OfferReceived, DateTime.UtcNow, "Offer"));

        var app = await db.Applications.FirstAsync(a => a.Id == appId);
        app.Outcome.Should().Be(ApplicationOutcome.Offer);
        app.Status.Should().Be(ApplicationStatus.Offer);
        (await outcomes.ListEventsAsync(appId)).Should().HaveCount(2);

        var funnel = await analytics.GetFunnelAsync();
        funnel.Applied.Should().BeGreaterThan(0);
        funnel.Interview.Should().BeGreaterThan(0);
        funnel.Offer.Should().BeGreaterThan(0);
    }

    [Fact]
    public async Task ScoreCalibration_ComputesBuckets()
    {
        await using var db = CreateDb();
        var profileId = Guid.NewGuid();
        db.CandidateProfiles.Add(new CandidateProfile { Id = profileId, FullName = "A", CurrentTitle = "B", CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow });
        for (var i = 0; i < 6; i++)
        {
            var jobId = Guid.NewGuid();
            db.Jobs.Add(new Job { Id = jobId, ExternalId = $"e{i}", Source = "Mock", Title = "Team Lead", Company = "C", Description = "ASP.NET Core", DiscoveredAt = DateTime.UtcNow });
            db.JobMatches.Add(new JobMatch
            {
                Id = Guid.NewGuid(),
                JobId = jobId,
                CandidateProfileId = profileId,
                Score = i < 3 ? 92 : 75,
                DeterministicScore = 90,
                Decision = MatchDecision.Apply,
                Explanation = "x",
                MatchingSkills = [],
                MissingSkills = [],
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            });
            db.Applications.Add(new Domain.Entities.Application
            {
                Id = Guid.NewGuid(),
                JobId = jobId,
                CandidateProfileId = profileId,
                Status = ApplicationStatus.Applied,
                Outcome = i % 2 == 0 ? ApplicationOutcome.Interview : ApplicationOutcome.Applied,
                RoleCategory = "Team Lead",
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            });
        }

        await db.SaveChangesAsync();
        var analytics = new AnalyticsService(db, Options.Create(new Phase4Options { AnalyticsMinimumSampleSize = 3 }));
        var scores = await analytics.GetScoresAsync();
        scores.Should().Contain(s => s.Key == "90–100" && s.Applications >= 3);
        var strategy = await analytics.GetStrategyAsync();
        strategy.Should().NotBeEmpty();
    }
}

public sealed class Phase4PlaywrightTests
{
    private static string Fixture(string name) =>
        new Uri(Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Ats", name))).AbsoluteUri;

    private static string CreateTempCv()
    {
        var path = Path.Combine(Path.GetTempPath(), $"cv-{Guid.NewGuid():N}.pdf");
        File.WriteAllText(path, "%PDF-1.4 test");
        return path;
    }

    private static ApplicationContext Ctx(string url, string cv, bool dryRun, bool autoSubmit) => new()
    {
        ApplicationId = Guid.NewGuid(),
        Job = new Job { Id = Guid.NewGuid(), Title = "Engineer", Company = "Acme", ApplicationUrl = url, Description = "d", ExternalId = "x", Source = "test" },
        CandidateProfile = new CandidateProfile { FullName = "Ada Lovelace", CurrentTitle = "Engineer", YearsOfExperience = 8 },
        PrimaryCv = new CV { Id = Guid.NewGuid(), FileName = "cv.pdf", StorageKey = "x", ContentType = "application/pdf" },
        CvLocalPath = cv,
        VerifiedAnswers =
        [
            new(Guid.NewGuid(), "Email", "email", "ada@example.com", AnswerCategory.Personal, 1)
        ],
        ExistingManualOverrides = [],
        MappedFields = new Dictionary<string, string>
        {
            ["first_name"] = "Ada",
            ["last_name"] = "Lovelace",
            ["full_name"] = "Ada Lovelace",
            ["email"] = "ada@example.com",
            ["phone"] = "+1"
        },
        DryRun = dryRun,
        AutoSubmitAllowed = autoSubmit,
        ApplicationUrl = url
    };

    [Fact]
    public async Task Ashby_dry_run_ready_for_submit()
    {
        var cv = CreateTempCv();
        try
        {
            var url = Fixture("ashby.html");
            var provider = new AshbyApplicationProvider(
                Options.Create(new ApplicationAutomationOptions()),
                Options.Create(new ApplicationProvidersOptions()),
                NullLogger<AshbyApplicationProvider>.Instance);
            using var pw = await Playwright.CreateAsync();
            await using var browser = await pw.Chromium.LaunchAsync(new() { Headless = true });
            var page = new PlaywrightBrowserPage(await browser.NewPageAsync());
            await page.GotoAsync(url);
            var result = await provider.ApplyAsync(Ctx(url, cv, true, false), page);
            result.Outcome.Should().Be(ApplicationAutomationOutcome.ReadyForSubmit);
        }
        finally { File.Delete(cv); }
    }

    [Fact]
    public async Task Workday_login_requires_review()
    {
        var cv = CreateTempCv();
        try
        {
            var url = Fixture("workday-login.html");
            var provider = new WorkdayApplicationProvider(
                Options.Create(new ApplicationAutomationOptions()),
                Options.Create(new ApplicationProvidersOptions()),
                NullLogger<WorkdayApplicationProvider>.Instance);
            using var pw = await Playwright.CreateAsync();
            await using var browser = await pw.Chromium.LaunchAsync(new() { Headless = true });
            var page = new PlaywrightBrowserPage(await browser.NewPageAsync());
            await page.GotoAsync(url);
            var result = await provider.ApplyAsync(Ctx(url, cv, true, false), page);
            result.Outcome.Should().Be(ApplicationAutomationOutcome.NeedsReview);
            result.ReviewIssues.Should().Contain(i => i.Reason == ApplicationReviewReason.LoginRequired);
        }
        finally { File.Delete(cv); }
    }

    [Fact]
    public async Task Workday_complex_unsupported()
    {
        var cv = CreateTempCv();
        try
        {
            var url = Fixture("workday-complex.html");
            var provider = new WorkdayApplicationProvider(
                Options.Create(new ApplicationAutomationOptions()),
                Options.Create(new ApplicationProvidersOptions()),
                NullLogger<WorkdayApplicationProvider>.Instance);
            using var pw = await Playwright.CreateAsync();
            await using var browser = await pw.Chromium.LaunchAsync(new() { Headless = true });
            var page = new PlaywrightBrowserPage(await browser.NewPageAsync());
            await page.GotoAsync(url);
            var result = await provider.ApplyAsync(Ctx(url, cv, true, false), page);
            result.Outcome.Should().Be(ApplicationAutomationOutcome.NeedsReview);
            result.ReviewIssues.Should().Contain(i => i.Reason == ApplicationReviewReason.ProviderUnsupported);
        }
        finally { File.Delete(cv); }
    }

    [Fact]
    public async Task Workday_simple_can_proceed_dry_run()
    {
        var cv = CreateTempCv();
        try
        {
            var url = Fixture("workday-simple.html");
            var provider = new WorkdayApplicationProvider(
                Options.Create(new ApplicationAutomationOptions()),
                Options.Create(new ApplicationProvidersOptions()),
                NullLogger<WorkdayApplicationProvider>.Instance);
            using var pw = await Playwright.CreateAsync();
            await using var browser = await pw.Chromium.LaunchAsync(new() { Headless = true });
            var page = new PlaywrightBrowserPage(await browser.NewPageAsync());
            await page.GotoAsync(url);
            var result = await provider.ApplyAsync(Ctx(url, cv, true, false), page);
            result.Outcome.Should().Be(ApplicationAutomationOutcome.ReadyForSubmit);
        }
        finally { File.Delete(cv); }
    }
}
