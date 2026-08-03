using FluentAssertions;
using JobAgent.Application.Matching;
using JobAgent.Domain.Enums;

namespace JobAgent.Tests.Matching;

public sealed class PrimaryStackAnalyzerTests
{
    [Fact]
    public void HasDotNet_RejectsPolyglotLaundryList()
    {
        var description =
            "Experience with at least one scripting or programming language such as python, javascript, java, c#, or sql";
        PrimaryStackAnalyzer.HasDotNetPrimaryEvidence("Solutions Architect", description)
            .Should().BeFalse();
    }

    [Fact]
    public void HasDotNet_AcceptsAspNetCoreRequirement()
    {
        PrimaryStackAnalyzer.HasDotNetPrimaryEvidence(
                "Backend Engineer",
                "Required: ASP.NET Core, C#, Entity Framework Core, SQL Server.")
            .Should().BeTrue();
    }

    [Fact]
    public void IndiaLocation_IsGeoRestricted_EvenWhenDescriptionSaysWorldwide()
    {
        PrimaryStackAnalyzer.IsGeoRestricted(
                "India",
                "Help partners worldwide. Candidates who are based in India for our remote working model.",
                WorkMode.Remote)
            .Should().BeTrue();
    }

    [Fact]
    public void BrazilResidency_IsGeoRestricted_ForBareRemoteLocation()
    {
        PrimaryStackAnalyzer.IsGeoRestricted(
                "Remote",
                "Remote for candidates located in Belo Horizonte, Brazil.",
                WorkMode.Remote)
            .Should().BeTrue();
    }

    [Fact]
    public void WorldwideRemote_IsNotGeoRestricted()
    {
        PrimaryStackAnalyzer.IsGeoRestricted(
                "Remote - Worldwide",
                "Work from anywhere. Fully remote worldwide.",
                WorkMode.Remote)
            .Should().BeFalse();
    }
}
