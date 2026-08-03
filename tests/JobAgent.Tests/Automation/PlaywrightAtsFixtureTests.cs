using FluentAssertions;
using JobAgent.Application.Automation;
using JobAgent.Application.Options;
using JobAgent.Domain.Entities;
using JobAgent.Domain.Enums;
using JobAgent.Infrastructure.Automation;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Playwright;

namespace JobAgent.Tests.Automation;

public sealed class PlaywrightAtsFixtureTests : IAsyncLifetime
{
    private static string Fixture(string name) =>
        new Uri(Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Ats", name))).AbsoluteUri;

    private static string CreateTempCv()
    {
        var path = Path.Combine(Path.GetTempPath(), $"cv-{Guid.NewGuid():N}.pdf");
        File.WriteAllText(path, "%PDF-1.4 test cv");
        return path;
    }

    private ApplicationContext BuildContext(string url, bool dryRun, bool autoSubmit, string cvPath)
    {
        return new ApplicationContext
        {
            ApplicationId = Guid.NewGuid(),
            Job = new Job
            {
                Id = Guid.NewGuid(),
                Title = "Engineer",
                Company = "Acme",
                ApplicationUrl = url,
                Description = "desc",
                ExternalId = "x",
                Source = "test"
            },
            CandidateProfile = new CandidateProfile
            {
                FullName = "Ada Lovelace",
                CurrentTitle = "Engineer",
                YearsOfExperience = 8
            },
            PrimaryCv = new CV { Id = Guid.NewGuid(), FileName = "cv.pdf", StorageKey = "x", ContentType = "application/pdf" },
            CvLocalPath = cvPath,
            VerifiedAnswers =
            [
                new VerifiedAnswerSnapshot(Guid.NewGuid(), "Email", "email", "ada@example.com", AnswerCategory.Personal, 1),
                new VerifiedAnswerSnapshot(Guid.NewGuid(), "Phone", "phone", "+15551212", AnswerCategory.Personal, 1)
            ],
            ExistingManualOverrides = [],
            MappedFields = new Dictionary<string, string>
            {
                ["first_name"] = "Ada",
                ["last_name"] = "Lovelace",
                ["full_name"] = "Ada Lovelace",
                ["email"] = "ada@example.com",
                ["phone"] = "+15551212",
                ["years_of_experience"] = "8",
                ["linkedin"] = "https://linkedin.com/in/ada"
            },
            DryRun = dryRun,
            AutoSubmitAllowed = autoSubmit,
            ApplicationUrl = url
        };
    }

    [Fact]
    public async Task Greenhouse_dry_run_reaches_ready_for_submit_without_success_page()
    {
        var cv = CreateTempCv();
        try
        {
            var url = Fixture("greenhouse.html");
            var provider = new GreenhouseApplicationProvider(
                Options.Create(new ApplicationAutomationOptions { AnswerConfidenceThreshold = 0.85 }),
                Options.Create(new ApplicationProvidersOptions()),
                NullLogger<GreenhouseApplicationProvider>.Instance);

            using var playwright = await Playwright.CreateAsync();
            await using var browser = await playwright.Chromium.LaunchAsync(new() { Headless = true });
            var page = await browser.NewPageAsync();
            var browserPage = new PlaywrightBrowserPage(page);
            await browserPage.GotoAsync(url);

            var result = await provider.ApplyAsync(BuildContext(url, dryRun: true, autoSubmit: false, cv), browserPage);
            result.Outcome.Should().Be(ApplicationAutomationOutcome.ReadyForSubmit);
            result.FilledFields.Should().ContainKey("first_name");
            result.FilledFields.Should().ContainKey("email");
            (await browserPage.UrlAsync()).Should().Contain("greenhouse.html");
        }
        finally
        {
            File.Delete(cv);
        }
    }

    [Fact]
    public async Task Lever_dry_run_fills_standard_fields()
    {
        var cv = CreateTempCv();
        try
        {
            var url = Fixture("lever.html");
            var provider = new LeverApplicationProvider(
                Options.Create(new ApplicationAutomationOptions()),
                Options.Create(new ApplicationProvidersOptions()),
                NullLogger<LeverApplicationProvider>.Instance);

            using var playwright = await Playwright.CreateAsync();
            await using var browser = await playwright.Chromium.LaunchAsync(new() { Headless = true });
            var page = await browser.NewPageAsync();
            var browserPage = new PlaywrightBrowserPage(page);
            await browserPage.GotoAsync(url);

            var result = await provider.ApplyAsync(BuildContext(url, true, false, cv), browserPage);
            result.Outcome.Should().Be(ApplicationAutomationOutcome.ReadyForSubmit);
            result.Steps.Any(s => s.Action == "UploadCv" || s.Action == "FieldFilled").Should().BeTrue();
        }
        finally
        {
            File.Delete(cv);
        }
    }

    [Fact]
    public async Task Generic_dry_run_stops_before_submit()
    {
        var cv = CreateTempCv();
        try
        {
            var url = Fixture("generic.html");
            var provider = new GenericApplicationProvider(
                Options.Create(new ApplicationAutomationOptions()),
                Options.Create(new ApplicationProvidersOptions()),
                NullLogger<GenericApplicationProvider>.Instance);

            using var playwright = await Playwright.CreateAsync();
            await using var browser = await playwright.Chromium.LaunchAsync(new() { Headless = true });
            var page = await browser.NewPageAsync();
            var browserPage = new PlaywrightBrowserPage(page);
            await browserPage.GotoAsync(url);

            var result = await provider.ApplyAsync(BuildContext(url, dryRun: true, autoSubmit: false, cv), browserPage);
            result.Outcome.Should().Be(ApplicationAutomationOutcome.ReadyForSubmit);
        }
        finally
        {
            File.Delete(cv);
        }
    }

    [Fact]
    public async Task Generic_explicit_submit_can_apply_on_simple_form()
    {
        var cv = CreateTempCv();
        try
        {
            var url = Fixture("generic.html");
            var provider = new GenericApplicationProvider(
                Options.Create(new ApplicationAutomationOptions()),
                Options.Create(new ApplicationProvidersOptions()),
                NullLogger<GenericApplicationProvider>.Instance);

            using var playwright = await Playwright.CreateAsync();
            await using var browser = await playwright.Chromium.LaunchAsync(new() { Headless = true });
            var page = await browser.NewPageAsync();
            var browserPage = new PlaywrightBrowserPage(page);
            await browserPage.GotoAsync(url);

            var result = await provider.ApplyAsync(BuildContext(url, dryRun: false, autoSubmit: true, cv), browserPage);
            result.Outcome.Should().Be(ApplicationAutomationOutcome.Applied);
        }
        finally
        {
            File.Delete(cv);
        }
    }

    [Fact]
    public async Task Unknown_required_question_creates_review()
    {
        var cv = CreateTempCv();
        try
        {
            var url = Fixture("unknown-question.html");
            var provider = new GreenhouseApplicationProvider(
                Options.Create(new ApplicationAutomationOptions { AnswerConfidenceThreshold = 0.85 }),
                Options.Create(new ApplicationProvidersOptions()),
                NullLogger<GreenhouseApplicationProvider>.Instance);

            using var playwright = await Playwright.CreateAsync();
            await using var browser = await playwright.Chromium.LaunchAsync(new() { Headless = true });
            var page = await browser.NewPageAsync();
            var browserPage = new PlaywrightBrowserPage(page);
            await browserPage.GotoAsync(url);

            var result = await provider.ApplyAsync(BuildContext(url, true, false, cv), browserPage);
            result.Outcome.Should().Be(ApplicationAutomationOutcome.NeedsReview);
            result.ReviewIssues.Should().Contain(i => i.Reason == ApplicationReviewReason.UnknownQuestion);
        }
        finally
        {
            File.Delete(cv);
        }
    }

    [Fact]
    public async Task Captcha_stops_safely()
    {
        var cv = CreateTempCv();
        try
        {
            var url = Fixture("captcha.html");
            var provider = new GenericApplicationProvider(
                Options.Create(new ApplicationAutomationOptions()),
                Options.Create(new ApplicationProvidersOptions()),
                NullLogger<GenericApplicationProvider>.Instance);

            using var playwright = await Playwright.CreateAsync();
            await using var browser = await playwright.Chromium.LaunchAsync(new() { Headless = true });
            var page = await browser.NewPageAsync();
            var browserPage = new PlaywrightBrowserPage(page);
            await browserPage.GotoAsync(url);

            var result = await provider.ApplyAsync(BuildContext(url, true, false, cv), browserPage);
            result.Outcome.Should().Be(ApplicationAutomationOutcome.NeedsReview);
            result.ReviewIssues.Should().Contain(i => i.Reason == ApplicationReviewReason.Captcha);
        }
        finally
        {
            File.Delete(cv);
        }
    }

    [Fact]
    public async Task Login_required_stops_safely()
    {
        var cv = CreateTempCv();
        try
        {
            var url = Fixture("login.html");
            var provider = new GenericApplicationProvider(
                Options.Create(new ApplicationAutomationOptions()),
                Options.Create(new ApplicationProvidersOptions()),
                NullLogger<GenericApplicationProvider>.Instance);

            using var playwright = await Playwright.CreateAsync();
            await using var browser = await playwright.Chromium.LaunchAsync(new() { Headless = true });
            var page = await browser.NewPageAsync();
            var browserPage = new PlaywrightBrowserPage(page);
            await browserPage.GotoAsync(url);

            var result = await provider.ApplyAsync(BuildContext(url, true, false, cv), browserPage);
            result.Outcome.Should().Be(ApplicationAutomationOutcome.NeedsReview);
            result.ReviewIssues.Should().Contain(i => i.Reason == ApplicationReviewReason.LoginRequired);
        }
        finally
        {
            File.Delete(cv);
        }
    }

    [Fact]
    public async Task Manual_submit_detects_success()
    {
        var cv = CreateTempCv();
        try
        {
            var url = Fixture("greenhouse.html");
            var provider = new GreenhouseApplicationProvider(
                Options.Create(new ApplicationAutomationOptions()),
                Options.Create(new ApplicationProvidersOptions()),
                NullLogger<GreenhouseApplicationProvider>.Instance);

            using var playwright = await Playwright.CreateAsync();
            await using var browser = await playwright.Chromium.LaunchAsync(new() { Headless = true });
            var page = await browser.NewPageAsync();
            var browserPage = new PlaywrightBrowserPage(page);
            await browserPage.GotoAsync(url);

            var result = await provider.ApplyAsync(BuildContext(url, dryRun: false, autoSubmit: true, cv), browserPage);
            result.Outcome.Should().Be(ApplicationAutomationOutcome.Applied);
            (await browserPage.UrlAsync()).Should().Contain("success");
        }
        finally
        {
            File.Delete(cv);
        }
    }

    [Fact]
    public async Task Uncertain_submit_never_marks_applied()
    {
        var cv = CreateTempCv();
        try
        {
            var url = Fixture("uncertain-submit.html");
            var provider = new GreenhouseApplicationProvider(
                Options.Create(new ApplicationAutomationOptions()),
                Options.Create(new ApplicationProvidersOptions()),
                NullLogger<GreenhouseApplicationProvider>.Instance);

            using var playwright = await Playwright.CreateAsync();
            await using var browser = await playwright.Chromium.LaunchAsync(new() { Headless = true });
            var page = await browser.NewPageAsync();
            var browserPage = new PlaywrightBrowserPage(page);
            await browserPage.GotoAsync(url);

            var result = await provider.ApplyAsync(BuildContext(url, dryRun: false, autoSubmit: true, cv), browserPage);
            result.Outcome.Should().Be(ApplicationAutomationOutcome.NeedsReview);
            result.ReviewIssues.Should().Contain(i => i.Reason == ApplicationReviewReason.SubmissionUncertain);
        }
        finally
        {
            File.Delete(cv);
        }
    }

    public Task InitializeAsync() => Task.CompletedTask;
    public Task DisposeAsync() => Task.CompletedTask;
}
