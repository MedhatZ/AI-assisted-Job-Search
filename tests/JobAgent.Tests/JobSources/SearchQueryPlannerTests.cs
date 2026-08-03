using System.Text.Json;
using FluentAssertions;
using JobAgent.Application.JobSources;
using JobAgent.Domain.Entities;
using JobAgent.Domain.Enums;
using Xunit;

namespace JobAgent.Tests.JobSources;

public class SearchQueryPlannerTests
{
    private readonly SearchQueryPlanner _sut = new();

    private static CandidateProfile Candidate(params string[] locations) => new()
    {
        Id = Guid.NewGuid(),
        FullName = "Test Candidate",
        CurrentTitle = "Senior .NET Developer",
        YearsOfExperience = 20,
        PreferredWorkMode = WorkMode.Remote,
        PreferredLocations = locations.ToList()
    };

    private static JobSearchProfile Profile(string name, string[] titles, string[]? excluded = null) => new()
    {
        Id = Guid.NewGuid(),
        Name = name,
        Enabled = true,
        Priority = 100,
        TitlesJson = JsonSerializer.Serialize(titles),
        ExcludedKeywordsJson = JsonSerializer.Serialize(excluded ?? [])
    };

    [Fact]
    public void Plan_EmitsAllCanonicalFamilies()
    {
        var plan = _sut.Plan(Candidate("Germany"), []);

        plan.Queries.Select(q => q.Family).Distinct().Should().BeEquivalentTo(
            "Senior .NET", "Lead .NET", "Backend .NET", "Full Stack .NET", "Architect/Principal .NET");

        var terms = plan.Queries.Select(q => q.Term).ToList();
        terms.Should().Contain(
        [
            "Senior .NET Developer", "Senior .NET Engineer", "Senior C# Developer", "Senior C# Engineer",
            "Lead .NET Developer", "Lead .NET Engineer", ".NET Team Lead", "Tech Lead .NET",
            "Backend .NET Developer", "Backend .NET Engineer", "ASP.NET Core Developer",
            "Senior Full Stack .NET Developer", "Senior Full Stack .NET Engineer",
            ".NET React Developer", ".NET Angular Developer",
            ".NET Architect", "Software Architect .NET", "Principal .NET Engineer", "Staff .NET Engineer"
        ]);
    }

    [Theory]
    [InlineData("Software Engineer")]
    [InlineData("Developer")]
    [InlineData("Backend Engineer")]
    [InlineData("Staff Engineer")]
    [InlineData("Architect")]
    [InlineData("Senior Full Stack Developer")]
    [InlineData("Solution Architect")]
    public void BroadTerms_AreNeverStackQualified(string term) =>
        SearchQueryPlanner.IsStackQualified(term).Should().BeFalse();

    [Theory]
    [InlineData("Senior .NET Developer")]
    [InlineData("ASP.NET Core Developer")]
    [InlineData("Senior C# Engineer")]
    [InlineData("Blazor Developer")]
    public void StackQualifiedTerms_AreAccepted(string term) =>
        SearchQueryPlanner.IsStackQualified(term).Should().BeTrue();

    [Fact]
    public void Plan_DropsBroadProfileTitlesAndReportsThem()
    {
        var profile = Profile("Architect / Principal .NET",
            ["Software Architect", "Staff Engineer", ".NET Architect"]);

        var plan = _sut.Plan(Candidate("Germany"), [profile]);

        plan.Queries.Should().NotContain(q => q.Term == "Software Architect");
        plan.Queries.Should().NotContain(q => q.Term == "Staff Engineer");
        plan.Queries.Should().Contain(q => q.Term == ".NET Architect");
        plan.RejectedTerms.Should().Contain(r => r.StartsWith("Software Architect"));
        plan.RejectedTerms.Should().Contain(r => r.StartsWith("Staff Engineer"));
    }

    [Fact]
    public void Plan_AttributesStackQualifiedProfileTitlesToTheirProfile()
    {
        var profile = Profile("Full Stack .NET", ["ASP.NET React Developer"]);

        var plan = _sut.Plan(Candidate("Germany"), [profile]);
        var query = plan.Queries.First(q => q.Term == "ASP.NET React Developer");

        query.SearchProfileId.Should().Be(profile.Id);
        query.ProfileName.Should().Be("Full Stack .NET");
        query.Family.Should().Be("Full Stack .NET");
    }

    [Fact]
    public void Plan_CarriesProfileExcludedKeywords()
    {
        var profile = Profile("Senior .NET", ["Senior .NET Developer"], ["PHP", "iOS"]);

        var plan = _sut.Plan(Candidate("Germany"), [profile]);

        plan.Queries.First(q => q.Term == "Senior .NET Developer")
            .ExcludedKeywords.Should().BeEquivalentTo("PHP", "iOS");
    }

    [Fact]
    public void GeoTargets_PrioritiseGermanyThenEuropeThenEmeaThenWorldwide()
    {
        var candidate = Candidate("Remote", "EMEA", "Europe", "Germany");

        var plan = _sut.Plan(candidate, []);

        plan.GeoTargets.Select(g => g.Label).Should().ContainInOrder(
            "Germany", "Remote Europe", "Remote EMEA", "Remote worldwide");
    }

    [Fact]
    public void GeoTargets_DropCitiesAlreadyCoveredByTheirCountry()
    {
        var plan = _sut.Plan(Candidate("Germany", "Berlin", "Munich"), []);

        plan.GeoTargets.Should().ContainSingle(g => g.Country == "Germany");
        plan.GeoTargets.Should().NotContain(g => g.City != null);
    }

    [Fact]
    public void GeoTargets_KeepCityWhenItsCountryWasNotRequested()
    {
        var plan = _sut.Plan(Candidate("Berlin"), []);

        plan.GeoTargets.Should().ContainSingle()
            .Which.City.Should().Be("Berlin");
    }

    [Fact]
    public void GeoTargets_AddEmeaWhenEuropeIsPreferred()
    {
        var plan = _sut.Plan(Candidate("Europe"), []);

        plan.GeoTargets.Should().Contain(g => g.Scope == RemoteScope.Emea);
    }

    [Fact]
    public void GeoTargets_KeepGccInTheModel()
    {
        var plan = _sut.Plan(Candidate("Dubai", "Saudi Arabia"), []);

        plan.GeoTargets.Should().Contain(g => g.Scope == RemoteScope.Gcc && g.Country == "United Arab Emirates");
        plan.GeoTargets.Should().Contain(g => g.Scope == RemoteScope.Gcc && g.Country == "Saudi Arabia");
    }

    [Fact]
    public void GeoTargets_DefaultToWorldwideWhenNoPreferences()
    {
        var plan = _sut.Plan(Candidate(), []);
        plan.GeoTargets.Should().ContainSingle().Which.Scope.Should().Be(RemoteScope.Worldwide);
    }

    [Fact]
    public void Variants_CoverDotNetAndCSharpSpellings()
    {
        SearchQueryPlanner.BuildVariants("Senior .NET Developer").Should().Contain("Senior dotnet Developer");
        SearchQueryPlanner.BuildVariants("Senior C# Developer").Should().Contain("Senior CSharp Developer");
        SearchQueryPlanner.BuildVariants("Senior C# Developer").Should().Contain("Senior .NET Developer");
        SearchQueryPlanner.BuildVariants("ASP.NET Core Developer").Should().Contain("ASPNET Core Developer");
        SearchQueryPlanner.BuildVariants("ASP.NET Core Developer").Should().NotContain("ASPdotnet Core Developer");
    }

    [Fact]
    public void Plan_RespectsQueryCap()
    {
        var plan = _sut.Plan(Candidate("Germany", "Europe", "EMEA", "Remote"), [], maxQueries: 10);
        plan.Queries.Should().HaveCount(10);
    }

    [Fact]
    public void Plan_ForSingleProfile_OnlyUsesThatProfileTitles()
    {
        var wanted = Profile("Lead .NET", ["Lead .NET Developer"]);
        var other = Profile("Full Stack .NET", [".NET React Developer"]);

        var plan = _sut.Plan(Candidate("Germany"), [wanted, other], onlySearchProfileId: wanted.Id);

        plan.Queries.Should().Contain(q => q.Term == "Lead .NET Developer" && q.SearchProfileId == wanted.Id);
        plan.Queries.Should().NotContain(q => q.SearchProfileId == other.Id);
    }

    [Fact]
    public void EveryQuery_CarriesStackTokens()
    {
        var plan = _sut.Plan(Candidate("Germany"), []);
        plan.Queries.Should().OnlyContain(q => q.StackTokens.Count > 0);
    }
}
