using FluentAssertions;
using JobAgent.Application.Matching;
using JobAgent.Domain.Entities;
using JobAgent.Domain.Enums;

namespace JobAgent.Tests.Matching;

public sealed class JobRelevanceEvaluatorTests
{
    private readonly JobRelevanceEvaluator _sut = new();

    private static CandidateProfile Profile(params string[] coreSkills)
    {
        var profile = new CandidateProfile
        {
            Id = Guid.NewGuid(),
            FullName = "Test",
            CurrentTitle = "Senior .NET Developer",
            YearsOfExperience = 20,
            PreferredWorkMode = WorkMode.Remote,
            PreferredLocations = ["Remote", "Europe", "Germany"],
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
            Skills = coreSkills.Select(s => new CandidateSkill
            {
                IsCore = true,
                Skill = new Skill { Id = Guid.NewGuid(), Name = s }
            }).ToList()
        };
        return profile;
    }

    private static Job Job(string title, string description, string? location = null, WorkMode workMode = WorkMode.Remote) => new()
    {
        Id = Guid.NewGuid(),
        Title = title,
        Company = "Acme",
        Description = description,
        Location = location,
        Source = "Greenhouse",
        ExternalId = Guid.NewGuid().ToString(),
        WorkMode = workMode,
        DiscoveredAt = DateTime.UtcNow,
        ContentHash = "x",
        FirstSeenAt = DateTime.UtcNow,
        LastSeenAt = DateTime.UtcNow
    };

    [Theory]
    [InlineData("Product Manager", "Own roadmap for SaaS platform.")]
    [InlineData("Marketing Manager", "Lead growth campaigns.")]
    [InlineData("Incident Manager", "Coordinate operational incidents across teams.")]
    [InlineData("Competitive Intelligence Analyst", "Track competitor positioning.")]
    public void UnrelatedFamilies_AreIrrelevant(string title, string description)
    {
        var result = _sut.Evaluate(Profile("C#", "ASP.NET Core", ".NET"), Job(title, description), []);
        result.Status.Should().Be(JobCandidateRelevance.Irrelevant);
    }

    [Fact]
    public void SeniorDotNetDeveloper_IsRelevant()
    {
        var result = _sut.Evaluate(Profile("C#", "ASP.NET Core"), Job(
            "Senior .NET Developer",
            "Build microservices with C#, ASP.NET Core, SQL Server, Azure."), []);
        result.Status.Should().Be(JobCandidateRelevance.Relevant);
    }

    [Fact]
    public void AspNetCoreDeveloper_IsRelevant()
    {
        var result = _sut.Evaluate(Profile("C#"), Job(
            "ASP.NET Core Developer",
            "Develop REST APIs using ASP.NET Core and Entity Framework."), []);
        result.Status.Should().Be(JobCandidateRelevance.Relevant);
    }

    [Fact]
    public void BackendEngineer_WithDotNetInDescription_IsRelevant()
    {
        var result = _sut.Evaluate(Profile("C#", "SQL Server"), Job(
            "Backend Engineer",
            "Design APIs with C# and .NET. PostgreSQL and Docker experience."), []);
        result.Status.Should().Be(JobCandidateRelevance.Relevant);
    }

    [Fact]
    public void FullStackEngineer_WithDotNetAndReact_IsHighlyRelevant()
    {
        var result = _sut.Evaluate(Profile("C#", "React", "TypeScript"), Job(
            "Full Stack Engineer",
            "React/TypeScript frontend and ASP.NET Core backend on Azure."), []);
        result.Status.Should().Be(JobCandidateRelevance.Relevant);
        result.Reason.Should().Contain("alignment");
    }

    [Fact]
    public void RubyOnlyBackend_IsIrrelevant()
    {
        var result = _sut.Evaluate(Profile("C#", "ASP.NET Core"), Job(
            "Backend Engineer",
            "Ruby on Rails monolith. PostgreSQL. No .NET."), []);
        result.Status.Should().Be(JobCandidateRelevance.Irrelevant);
        result.RejectionCategory.Should().Be("Stack");
    }

    [Fact]
    public void PhpLaravelBrazilProductEngineer_IsIrrelevant()
    {
        var result = _sut.Evaluate(Profile("C#", "ASP.NET Core", "React", "REST APIs"), Job(
            "Staff Software Engineer, Product (Belo Horizonte)",
            "Build product features with PHP, Laravel, React, REST APIs, Docker, AWS. Remote for candidates located in Belo Horizonte, Brazil.",
            location: "Belo Horizonte, Brazil"), []);
        result.Status.Should().Be(JobCandidateRelevance.Irrelevant);
    }

    [Fact]
    public void ReactOnlyFrontend_IsIrrelevant()
    {
        var result = _sut.Evaluate(Profile("C#", "React"), Job(
            "Senior Frontend Engineer",
            "React and TypeScript SPA. No backend work."), []);
        result.Status.Should().Be(JobCandidateRelevance.Irrelevant);
    }

    [Fact]
    public void DevOpsOnly_IsIrrelevant()
    {
        var result = _sut.Evaluate(Profile("C#", "Docker"), Job(
            "Senior DevOps Engineer",
            "Kubernetes, Terraform, CI/CD. No application development."), []);
        result.Status.Should().Be(JobCandidateRelevance.Irrelevant);
        result.RejectionCategory.Should().Be("RoleFamily");
    }

    [Fact]
    public void StaffEngineer_WithoutDotNet_IsIrrelevant()
    {
        var result = _sut.Evaluate(Profile("C#", "React", "REST APIs"), Job(
            "Staff Software Engineer, Product",
            "Own product engineering with React, TypeScript, AWS, Docker, REST APIs. GraphQL."), []);
        result.Status.Should().Be(JobCandidateRelevance.Irrelevant);
    }

    [Fact]
    public void SoftwareEngineer_WithoutStackSignals_IsIrrelevant()
    {
        var result = _sut.Evaluate(Profile("C#"), Job(
            "Software Engineer",
            "Work with our mobile team on consumer features."), []);
        result.Status.Should().Be(JobCandidateRelevance.Irrelevant);
    }

    [Fact]
    public void BrazilOnlyRemote_IsRejectedByLocation()
    {
        var result = _sut.Evaluate(Profile("C#", ".NET"), Job(
            "Senior .NET Developer",
            "C# ASP.NET Core. Remote for candidates located in Sao Paulo, Brazil. Offices also in Europe and Dubai.",
            location: "São Paulo, Brazil"), []);
        result.Status.Should().Be(JobCandidateRelevance.Irrelevant);
        result.RejectionCategory.Should().Be("Location");
    }

    [Fact]
    public void IndiaLocation_NotMatchedByEuropeMentionInDescription()
    {
        var result = _sut.Evaluate(Profile("C#", ".NET"), Job(
            "Solutions Architect",
            "Work with .NET and cloud customers across Europe and the Middle East from our India hub.",
            location: "India"), []);
        result.Status.Should().Be(JobCandidateRelevance.Irrelevant);
        result.RejectionCategory.Should().Be("Location");
    }

    [Fact]
    public void IndiaSolutionsArchitect_WithWorldwideAndPolyglotCsharp_IsIrrelevant()
    {
        var result = _sut.Evaluate(Profile("C#", "ASP.NET Core", "React", "REST APIs"), Job(
            "Advisory Partner Solutions Architect",
            "Help partners worldwide. Candidates who are based in India for our remote working model. " +
            "Experience with at least one scripting or programming language such as python, javascript, java, c#, or sql.",
            location: "India"), []);
        result.Status.Should().Be(JobCandidateRelevance.Irrelevant);
        result.RejectionCategory.Should().Be("Location");
    }
}
