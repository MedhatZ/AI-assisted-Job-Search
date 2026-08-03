using FluentAssertions;
using JobAgent.Application.Matching;
using JobAgent.Application.Options;
using JobAgent.Domain.Entities;
using JobAgent.Domain.Enums;
using Microsoft.Extensions.Options;

namespace JobAgent.Tests.Matching;

public class MatchExplanationSemanticsTests
{
    private static readonly string FerchauDescription = """
        C# Developer (m/w/d)
        Womit du uns überzeugst
        * Abgeschlossenes Studium in Informatik, Software Engineering oder vergleichbare Qualifikation
        * Mehrjährige Erfahrung in der Softwareentwicklung mit C# und .NET
        * Fundierte Kenntnisse in objektorientierter Programmierung und Design Patterns
        * Erfahrung mit relationalen Datenbanken (SQL, SQL Server) und Versionskontrollsystemen (Git)
        * Kenntnisse in Webtechnologien wie ASP.NET, MVC, Web API sowie modernen Frontend-Frameworks (z. B. Angular, React)
        * Teamfähigkeit, analytisches Denken und gute Deutsch- (C1) sowie Englischkenntnisse
        """;

    [Fact]
    public async Task MissingSkills_AreJobRequirementsAbsentFromCandidate_NotUnusedCandidateSkills()
    {
        var sut = CreateSut();
        var profile = CreateMedhatLikeProfile();
        var job = CreateFerchauJob();

        var result = await sut.EvaluateAsync(profile, job);

        result.MissingSkills.Should().NotContain(s =>
            s.Contains("Docker", StringComparison.OrdinalIgnoreCase) ||
            s.Contains("PostgreSQL", StringComparison.OrdinalIgnoreCase) ||
            s.Contains("AWS", StringComparison.OrdinalIgnoreCase) ||
            s.Contains("Entity Framework", StringComparison.OrdinalIgnoreCase) ||
            s.Contains("Redis", StringComparison.OrdinalIgnoreCase));

        result.MatchingSkills.Should().Contain(s => s.Equals("C#", StringComparison.OrdinalIgnoreCase) ||
                                                    s.Contains("ASP.NET", StringComparison.OrdinalIgnoreCase));
        result.MatchingSkills.Should().Contain(s => s.Equals("git", StringComparison.OrdinalIgnoreCase) ||
                                                    s.Equals("Git", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Git_And_WebApi_CoveredByCandidateSkills_AreNotMissing()
    {
        var sut = CreateSut();
        var profile = CreateMedhatLikeProfile();
        var job = CreateFerchauJob();

        var result = await sut.EvaluateAsync(profile, job);

        result.MissingSkills.Should().NotContain(s => s.Contains("Git", StringComparison.OrdinalIgnoreCase));
        result.MissingSkills.Should().NotContain(s => s.Contains("Web API", StringComparison.OrdinalIgnoreCase));
        JobRequirementExtractor.CandidateHasSkill(result.CandidateSkillNames, "Git").Should().BeTrue();
        JobRequirementExtractor.CandidateHasSkill(result.CandidateSkillNames, "Web API").Should().BeTrue();
    }

    [Fact]
    public async Task UnknownRequirements_IncludeGermanAndDegree_NotAsMissingSkills()
    {
        var sut = CreateSut();
        var result = await sut.EvaluateAsync(CreateMedhatLikeProfile(), CreateFerchauJob());

        result.UnknownRequirements.Should().Contain(u => u.Contains("German", StringComparison.OrdinalIgnoreCase));
        result.UnknownRequirements.Should().Contain(u => u.Contains("degree", StringComparison.OrdinalIgnoreCase) ||
                                                         u.Contains("education", StringComparison.OrdinalIgnoreCase));
        result.MissingSkills.Should().NotContain(s => s.Contains("German", StringComparison.OrdinalIgnoreCase));
        result.MissingSkills.Should().NotContain(s => s.Contains("degree", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Location_GermanyPreference_CoversLeipzig()
    {
        var sut = CreateSut();
        var profile = CreateMedhatLikeProfile();
        var job = CreateFerchauJob();

        var result = await sut.EvaluateAsync(profile, job);

        result.IsBlocked.Should().BeFalse();
        result.LocationFitNote.Should().Contain("Germany");
        result.LocationFitNote.Should().Contain("Eligible");
        result.LocationFitNote.Should().NotContain("Not eligible");
        PrimaryStackAnalyzer.IsLocationEligible(profile, job).Should().BeTrue();
    }

    [Fact]
    public async Task Risks_IncludeOverqualificationAndUndisclosedSalary()
    {
        var sut = CreateSut();
        var result = await sut.EvaluateAsync(CreateMedhatLikeProfile(), CreateFerchauJob());

        result.Risks.Should().Contain(r => r.Contains("overqualification", StringComparison.OrdinalIgnoreCase));
        result.Risks.Should().Contain(r => r.Contains("Salary", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Explanation_UsesSemanticSections()
    {
        var sut = CreateSut();
        var result = await sut.EvaluateAsync(CreateMedhatLikeProfile(), CreateFerchauJob());

        result.Explanation.Should().Contain("Missing skills (required by job, absent from candidate):");
        result.Explanation.Should().Contain("Unknown candidate facts:");
        result.Explanation.Should().Contain("Location:");
        result.Explanation.Should().Contain("Risks:");
    }

    [Fact]
    public void Hybrid_DropsCandidateOwnedSkillsFromAiMissingList()
    {
        var hybrid = new HybridMatchingService(
            Options.Create(new MatchingOptions { DeterministicWeight = 0.6, AiWeight = 0.4, ApplyThreshold = 85, ReviewThreshold = 70 }),
            new PassthroughConfig());

        var deterministic = new JobMatchResult
        {
            Score = 87,
            Decision = MatchDecision.Review,
            MatchingSkills = ["C#", "ASP.NET Core", "git"],
            MissingSkills = ["MVC", "Design Patterns"],
            CandidateSkillNames = ["C#", "ASP.NET Core", "REST APIs", "git", "Docker", "AWS"],
            LocationFitNote = "Location eligibility: Eligible — Germany preference covers 'Leipzig, Germany'.",
            UnknownRequirements = ["German language proficiency (not confirmed in candidate facts)"],
            Risks = ["Salary not disclosed — compensation fit is unknown"],
            Explanation = "det"
        };

        var ai = new JobAgent.Application.Ai.JobAiAnalysisResult
        {
            Status = JobAgent.Domain.Enums.AiAnalysisStatus.Succeeded,
            FitScore = 78,
            Confidence = 0.6,
            Summary = "Strong C# fit",
            StrongMatches = ["C#"],
            MissingSkills =
            [
                "Docker",
                "Git (not listed explicitly)",
                "Web API",
                "MVC",
                "Computer Science degree (unknown)"
            ],
            Blockers = ["Location: Leipzig not in candidate's preferred locations (Berlin listed but not Leipzig)"],
            Risks = ["Candidate may be over-qualified"]
        };

        var result = hybrid.Combine(deterministic, ai);

        result.MissingSkills.Should().NotContain(s => s.Contains("Docker", StringComparison.OrdinalIgnoreCase));
        result.MissingSkills.Should().NotContain(s => s.Contains("Git", StringComparison.OrdinalIgnoreCase));
        result.MissingSkills.Should().NotContain(s => s.Contains("Web API", StringComparison.OrdinalIgnoreCase));
        result.MissingSkills.Should().Contain(s => s.Contains("MVC", StringComparison.OrdinalIgnoreCase));
        result.Explanation.Should().Contain("Germany preference covers");
        result.Explanation.Should().Contain("Preference notes");
        result.Explanation.Should().NotContain("Missing:\r\n* Docker");
    }

    [Fact]
    public void Extractor_DoesNotTreatUnusedCandidateSkillsAsMissing()
    {
        var requirements = JobRequirementExtractor.ExtractRequiredTechnologies("C# Developer", FerchauDescription);
        var missing = JobRequirementExtractor.FindMissingSkills(
            requirements,
            ["C#", "ASP.NET Core", "SQL Server", "REST APIs", "React", "git", "Docker", "AWS", "Redis", "PostgreSQL", "Entity Framework Core"]);

        missing.Should().NotContain(s => s.Contains("Docker", StringComparison.OrdinalIgnoreCase));
        missing.Should().NotContain(s => s.Contains("AWS", StringComparison.OrdinalIgnoreCase));
        missing.Should().NotContain(s => s.Contains("Redis", StringComparison.OrdinalIgnoreCase));
        missing.Should().NotContain(s => s.Contains("PostgreSQL", StringComparison.OrdinalIgnoreCase));
        missing.Should().NotContain(s => s.Contains("Git", StringComparison.OrdinalIgnoreCase));
        missing.Should().Contain(s => s.Contains("Design Patterns", StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData("previous experience", false)]
    [InlineData("Git required", true)]
    [InlineData("Versionskontrollsystemen (Git)", true)]
    [InlineData("digital transformation", false)]
    public void TextContainsSkill_Git_UsesWordBoundary(string text, bool expected)
    {
        TechnologyNormalizer.TextContainsSkill(text, "git").Should().Be(expected);
    }

    private static JobMatchingService CreateSut() =>
        new(Options.Create(new MatchingOptions
        {
            ApplyThreshold = 85,
            ReviewThreshold = 55,
            DeterministicWeight = 0.6,
            AiWeight = 0.4
        }));

    private static Job CreateFerchauJob() => new()
    {
        Id = Guid.NewGuid(),
        Title = "C# Developer (m/w/d)",
        Company = "FERCHAU GmbH Niederlassung Leipzig",
        Location = "Leipzig, Sachsen, Germany",
        WorkMode = WorkMode.Unknown,
        Description = FerchauDescription,
        Source = "Arbeitsagentur",
        ExternalId = "ferchau-1",
        ContentHash = "ferchau"
    };

    private static CandidateProfile CreateMedhatLikeProfile()
    {
        var profileId = Guid.NewGuid();
        var skills = new (string Name, bool Core)[]
        {
            ("ASP.NET Core", true),
            ("C#", true),
            ("SQL Server", true),
            ("React", true),
            ("REST APIs", true),
            ("Docker", false),
            ("AWS", false),
            ("Entity Framework Core", false),
            ("PostgreSQL", false),
            ("Redis", false),
            ("git", false),
            ("TypeScript", false),
            ("Azure", false)
        };

        return new CandidateProfile
        {
            Id = profileId,
            FullName = "Medhat Ali",
            CurrentTitle = "Senior Team Leader .NET Developer",
            YearsOfExperience = 20,
            PreferredWorkMode = WorkMode.Unknown,
            PreferredLocations = ["Remote", "Europe", "Germany", "Berlin", "UAE", "Dubai"],
            MinimumSalary = 3500,
            Currency = "USD",
            Skills = skills.Select(s => new CandidateSkill
            {
                CandidateProfileId = profileId,
                SkillId = Guid.NewGuid(),
                IsCore = s.Core,
                YearsOfExperience = 5,
                ProficiencyLevel = ProficiencyLevel.Expert,
                Skill = new Skill
                {
                    Id = Guid.NewGuid(),
                    Name = s.Name,
                    NormalizedName = TechnologyNormalizer.Normalize(s.Name)
                }
            }).ToList()
        };
    }

    private sealed class PassthroughConfig : IMatchingConfigurationProvider
    {
        private readonly MatchingOptions _options = new()
        {
            ApplyThreshold = 85,
            ReviewThreshold = 70,
            DeterministicWeight = 0.6,
            AiWeight = 0.4
        };

        public Task<MatchingOptions> GetActiveAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(_options);

        public MatchingOptions PeekActiveOrFallback() => _options;
        public Guid? ActiveVersionId => null;
        public void Invalidate() { }
    }
}
