using FluentAssertions;
using JobAgent.Application.JobSources;
using JobAgent.Application.Normalization;
using JobAgent.Domain.Enums;

namespace JobAgent.Tests.Normalization;

public class JobNormalizerTests
{
    private readonly JobNormalizer _sut = new();

    [Fact]
    public void Normalize_TrimsFields_AndBuildsHashAndUrl()
    {
        var result = _sut.Normalize(new JobSourceResult
        {
            ExternalId = "  abc  ",
            Source = " Mock ",
            Title = "  Senior   .NET  Developer ",
            Company = " Contoso  ",
            Location = " Berlin ",
            WorkMode = WorkMode.Remote,
            Description = "Build APIs",
            ApplicationUrl = "https://Example.com/jobs/1/?utm_source=test&utm_campaign=x",
            SalaryMin = 10,
            SalaryMax = 20,
            Currency = "eur",
            PostedAt = DateTime.UtcNow
        });

        result.Title.Should().Be("Senior .NET Developer");
        result.Company.Should().Be("Contoso");
        result.ExternalId.Should().Be("abc");
        result.Source.Should().Be("Mock");
        result.Currency.Should().Be("EUR");
        result.NormalizedUrl.Should().Be("https://example.com/jobs/1");
        result.ContentHash.Should().NotBeNullOrWhiteSpace();
        result.ContentHash.Length.Should().Be(64);
    }

    [Fact]
    public void NormalizeUrl_RemovesTrackingAndTrailingSlash()
    {
        var url = JobNormalizer.NormalizeUrl("https://CAREERS.example.com/apply/123/?fbclid=abc&utm_source=x");
        url.Should().Be("https://careers.example.com/apply/123");
    }

    [Fact]
    public void ComputeContentHash_IsStable()
    {
        var a = JobNormalizer.ComputeContentHash("Title", "Company", "Desc");
        var b = JobNormalizer.ComputeContentHash("title", "company", "desc");
        a.Should().Be(b);
    }
}
