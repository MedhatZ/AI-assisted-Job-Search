using FluentAssertions;
using JobAgent.Application.Automation;
using JobAgent.Application.Options;
using JobAgent.Domain.Entities;
using JobAgent.Domain.Enums;
using JobAgent.Infrastructure.Automation;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace JobAgent.Tests.Automation;

public sealed class ApplicationProviderResolverTests
{
    private static IApplicationProviderResolver CreateResolver()
    {
        var auto = Options.Create(new ApplicationAutomationOptions());
        var providers = Options.Create(new ApplicationProvidersOptions());
        IApplicationProvider[] list =
        [
            new GreenhouseApplicationProvider(auto, providers, NullLogger<GreenhouseApplicationProvider>.Instance),
            new LeverApplicationProvider(auto, providers, NullLogger<LeverApplicationProvider>.Instance),
            new WorkdayApplicationProvider(auto, providers, NullLogger<WorkdayApplicationProvider>.Instance),
            new GenericApplicationProvider(auto, providers, NullLogger<GenericApplicationProvider>.Instance)
        ];
        return new ApplicationProviderResolver(list, providers);
    }

    [Theory]
    [InlineData("https://boards.greenhouse.io/acme/jobs/123", "Greenhouse")]
    [InlineData("https://job-boards.greenhouse.io/acme/jobs/123", "Greenhouse")]
    [InlineData("https://jobs.lever.co/acme/abc", "Lever")]
    [InlineData("https://acme.myworkdayjobs.com/en-US/careers/job/123", "Workday")]
    [InlineData("https://careers.example.com/apply/123", "Generic")]
    public void Resolve_selects_expected_provider(string url, string expected)
    {
        var resolver = CreateResolver();
        resolver.Resolve(new Uri(url)).Name.Should().Be(expected);
    }

    [Fact]
    public void ListProviders_includes_core_ats()
    {
        var names = CreateResolver().ListProviders().Select(p => p.Name).ToList();
        names.Should().Contain(["Greenhouse", "Lever", "Workday", "Generic"]);
    }
}

public sealed class ApplicationFieldMapperTests
{
    [Fact]
    public async Task MapAsync_uses_profile_and_verified_answers()
    {
        var mapper = new ApplicationFieldMapper(Options.Create(new ApplicationAutomationOptions
        {
            AnswerConfidenceThreshold = 0.85
        }));

        var profile = new CandidateProfile
        {
            FullName = "Ada Lovelace",
            CurrentTitle = "Engineer",
            YearsOfExperience = 5,
            PreferredWorkMode = WorkMode.Remote,
            PreferredLocations = ["Remote"],
            MinimumSalary = 120000,
            Currency = "USD"
        };

        var answers = new List<VerifiedAnswerSnapshot>
        {
            new(Guid.NewGuid(), "Email", "email", "ada@example.com", AnswerCategory.Personal, 1.0),
            new(Guid.NewGuid(), "Phone", "phone", "+10000000000", AnswerCategory.Personal, 1.0)
        };

        var map = await mapper.MapAsync(profile, answers);
        map["first_name"].Value.Should().Be("Ada");
        map["last_name"].Value.Should().Be("Lovelace");
        map["email"].Value.Should().Be("ada@example.com");
        map["phone"].Value.Should().Be("+10000000000");
        map["current_title"].Value.Should().Be("Engineer");
    }

    [Fact]
    public async Task MapAsync_does_not_invent_missing_email()
    {
        var mapper = new ApplicationFieldMapper(Options.Create(new ApplicationAutomationOptions()));
        var profile = new CandidateProfile { FullName = "Test User", CurrentTitle = "Dev" };
        var map = await mapper.MapAsync(profile, []);
        map["email"].Value.Should().BeNull();
        map["email"].IsKnown.Should().BeFalse();
    }
}
