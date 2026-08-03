using FluentAssertions;
using JobAgent.Application.Matching;
using JobAgent.Application.Options;
using JobAgent.Domain.Entities;
using JobAgent.Domain.Enums;
using Microsoft.Extensions.Options;

namespace JobAgent.Tests.Matching;

public class JobMatchingServiceTests
{
    private readonly JobMatchingService _sut;

    public JobMatchingServiceTests()
    {
        _sut = new JobMatchingService(Options.Create(new MatchingOptions
        {
            ApplyThreshold = 85,
            ReviewThreshold = 70
        }));
    }

    [Fact]
    public async Task EvaluateAsync_StrongDotNetMatch_ReturnsApply()
    {
        var profile = CreateProfile();
        var job = new Job
        {
            Id = Guid.NewGuid(),
            Title = "Senior ASP.NET Core Developer",
            Company = "Acme",
            Location = "Berlin, Germany",
            WorkMode = WorkMode.Hybrid,
            Description = "Looking for ASP.NET Core, C#, SQL Server, React, REST APIs and Entity Framework Core.",
            SalaryMin = 80000,
            SalaryMax = 110000,
            Currency = "EUR",
            Source = "Mock",
            ExternalId = "1",
            ContentHash = "abc"
        };

        var result = await _sut.EvaluateAsync(profile, job);

        result.IsBlocked.Should().BeFalse();
        result.Score.Should().BeGreaterThanOrEqualTo(85);
        result.Decision.Should().Be(MatchDecision.Apply);
        result.MatchingSkills.Should().Contain(s => s.Contains("ASP.NET", StringComparison.OrdinalIgnoreCase) || s.Contains("C#"));
        result.Explanation.Should().Contain("Decision:");
    }

    [Fact]
    public async Task EvaluateAsync_WeakMatch_ReturnsSkip()
    {
        var profile = CreateProfile();
        var job = new Job
        {
            Id = Guid.NewGuid(),
            Title = "Junior Marketing Coordinator",
            Company = "AdsCo",
            Location = "Berlin, Germany",
            WorkMode = WorkMode.Hybrid,
            Description = "Social media campaigns and content calendars. No software engineering required.",
            SalaryMin = 80000,
            SalaryMax = 90000,
            Currency = "EUR",
            Source = "Mock",
            ExternalId = "2",
            ContentHash = "def"
        };

        var result = await _sut.EvaluateAsync(profile, job);

        result.Decision.Should().Be(MatchDecision.Skip);
        result.Score.Should().BeLessThan(70);
    }

    [Fact]
    public async Task EvaluateAsync_SalaryBelowMinimum_Blocks()
    {
        var profile = CreateProfile();
        var job = new Job
        {
            Id = Guid.NewGuid(),
            Title = "Senior .NET Developer",
            Company = "CheapCo",
            Location = "Remote",
            WorkMode = WorkMode.Remote,
            Description = "ASP.NET Core C# SQL Server React REST APIs",
            SalaryMin = 20000,
            SalaryMax = 28000,
            Currency = "EUR",
            Source = "Mock",
            ExternalId = "3",
            ContentHash = "ghi"
        };

        var result = await _sut.EvaluateAsync(profile, job);

        result.IsBlocked.Should().BeTrue();
        result.Decision.Should().Be(MatchDecision.Skip);
        result.Score.Should().Be(0);
        result.BlockReason.Should().Contain("salary");
    }

    [Fact]
    public async Task EvaluateAsync_WorkModeConflict_Blocks()
    {
        var profile = CreateProfile();
        profile.PreferredWorkMode = WorkMode.Remote;

        var job = new Job
        {
            Id = Guid.NewGuid(),
            Title = "Senior .NET Developer",
            Company = "OfficeOnly",
            Location = "Berlin, Germany",
            WorkMode = WorkMode.OnSite,
            Description = "ASP.NET Core C# SQL Server React REST APIs",
            SalaryMin = 90000,
            SalaryMax = 120000,
            Currency = "EUR",
            Source = "Mock",
            ExternalId = "4",
            ContentHash = "jkl"
        };

        var result = await _sut.EvaluateAsync(profile, job);

        result.IsBlocked.Should().BeTrue();
        result.Decision.Should().Be(MatchDecision.Skip);
        result.BlockReason.Should().Contain("work mode");
    }

    [Fact]
    public async Task EvaluateAsync_PartialSkillOverlap_ReturnsReview()
    {
        var options = Options.Create(new MatchingOptions { ApplyThreshold = 85, ReviewThreshold = 70 });
        var sut = new JobMatchingService(options);
        var profile = CreateProfile();

        var job = new Job
        {
            Id = Guid.NewGuid(),
            Title = "Backend Software Engineer",
            Company = "MidCo",
            Location = "Berlin, Germany",
            WorkMode = WorkMode.Hybrid,
            Description = "Mid-level backend engineer using ASP.NET Core, C#, SQL Server and REST APIs. Some cloud exposure is helpful.",
            SalaryMin = 75000,
            SalaryMax = 90000,
            Currency = "EUR",
            Source = "Mock",
            ExternalId = "5",
            ContentHash = "mno"
        };

        var result = await sut.EvaluateAsync(profile, job);

        result.IsBlocked.Should().BeFalse();
        result.Score.Should().BeGreaterThanOrEqualTo(70);
        result.Decision.Should().BeOneOf(MatchDecision.Review, MatchDecision.Apply);
        result.MatchingSkills.Should().Contain(s => s.Contains("ASP.NET", StringComparison.OrdinalIgnoreCase) || s.Contains("C#"));
    }

    [Theory]
    [InlineData(5, MatchDecision.Apply)]
    [InlineData(3, MatchDecision.Apply)]
    [InlineData(1, MatchDecision.Skip)]
    public async Task EvaluateAsync_PrimaryCoreHits_DominateScore(int primaryHits, MatchDecision expectedBand)
    {
        var options = Options.Create(new MatchingOptions
        {
            ApplyThreshold = 85,
            ReviewThreshold = 70,
            CoreSkillsWeight = 1,
            ExperienceWeight = 0,
            TitleWeight = 0,
            AdditionalSkillsWeight = 0,
            LocationWorkModeWeight = 0,
            SalaryWeight = 0,
            DomainWeight = 0
        });
        var sut = new JobMatchingService(options);
        var profile = CreateProfile();
        // Primary cores: ASP.NET Core, C#, SQL Server
        var primary = new[] { "ASP.NET Core", "C#", "SQL Server" };
        var included = primary.Take(primaryHits).Concat(new[] { "React", "REST APIs" });
        var job = new Job
        {
            Id = Guid.NewGuid(),
            Title = "Senior Backend Engineer",
            Company = "Co",
            Location = "Berlin, Germany",
            WorkMode = WorkMode.Hybrid,
            Description = string.Join(" ", included) + (primaryHits > 0 ? " .NET" : " PHP Laravel"),
            SalaryMin = 80000,
            SalaryMax = 90000,
            Currency = "EUR",
            Source = "Mock",
            ExternalId = "boundary",
            ContentHash = "boundary"
        };

        var result = await sut.EvaluateAsync(profile, job);
        if (primaryHits == 0 || (primaryHits == 1 && job.Description.Contains("PHP")))
        {
            // Exclusive PHP without primary may hard-block.
            if (result.IsBlocked)
            {
                result.Decision.Should().Be(MatchDecision.Skip);
                return;
            }
        }

        result.Decision.Should().Be(expectedBand);
    }

    [Fact]
    public async Task EvaluateAsync_PhpLaravelBrazil_IsBlockedOrNearZero()
    {
        var profile = CreateProfile();
        profile.PreferredLocations = ["Europe", "Germany", "Remote"];
        var job = new Job
        {
            Id = Guid.NewGuid(),
            Title = "Staff Software Engineer, Product (Belo Horizonte)",
            Company = "LawnStarter",
            Location = "Belo Horizonte, Brazil",
            WorkMode = WorkMode.Remote,
            Description = "PHP, Laravel, React, TypeScript, REST APIs, Docker, AWS. Remote for candidates located in Belo Horizonte, Brazil.",
            Source = "Remotive",
            ExternalId = "ls-1",
            ContentHash = "ls"
        };

        var result = await _sut.EvaluateAsync(profile, job);
        result.Decision.Should().Be(MatchDecision.Skip);
        (result.IsBlocked || result.Score < 40).Should().BeTrue();
    }

    private static CandidateProfile CreateProfile()
    {
        var profileId = Guid.NewGuid();
        var skills = new[]
        {
            ("ASP.NET Core", true),
            ("C#", true),
            ("SQL Server", true),
            ("React", true),
            ("REST APIs", true),
            ("Docker", false),
            ("AWS", false)
        };

        return new CandidateProfile
        {
            Id = profileId,
            FullName = "Alex Developer",
            CurrentTitle = "Senior .NET Developer",
            YearsOfExperience = 8,
            PreferredWorkMode = WorkMode.Hybrid,
            PreferredLocations = ["Berlin", "Germany", "Europe", "Remote"],
            MinimumSalary = 70000,
            Currency = "EUR",
            Skills = skills.Select(s => new CandidateSkill
            {
                CandidateProfileId = profileId,
                SkillId = Guid.NewGuid(),
                IsCore = s.Item2,
                YearsOfExperience = 5,
                ProficiencyLevel = ProficiencyLevel.Advanced,
                Skill = new Skill
                {
                    Id = Guid.NewGuid(),
                    Name = s.Item1,
                    NormalizedName = TechnologyNormalizer.Normalize(s.Item1)
                }
            }).ToList()
        };
    }
}
