using System.Net;
using System.Text;
using FluentAssertions;
using JobAgent.Application.JobSources;
using JobAgent.Application.Options;
using JobAgent.Domain.Enums;
using JobAgent.Infrastructure.JobSources;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace JobAgent.Tests.JobSources;

public class JobicyJobSourceTests
{
    private const string Payload = """
    {
      "jobCount": 1,
      "jobs": [
        {
          "id": 146259,
          "url": "https://jobicy.com/jobs/146259-net-developer",
          "jobTitle": ".NET Developer",
          "companyName": "INNOCV Solutions",
          "jobGeo": "Spain",
          "jobLevel": "Midweight",
          "jobExcerpt": "Who are we?",
          "jobDescription": "<p>Experience with the latest versions of <strong>.NET</strong> and C#.</p>",
          "pubDate": "2026-07-14T12:10:06+00:00",
          "annualSalaryMin": 50000,
          "annualSalaryMax": 70000,
          "salaryCurrency": "EUR"
        }
      ]
    }
    """;

    private static JobicyJobSource Create(RecordingHandler handler, string? industry = "dev") =>
        new(
            new HttpClient(handler),
            Options.Create(new JobSourcesOptions
            {
                Jobicy = new JobicySourceOptions
                {
                    Enabled = true,
                    BaseUrl = "https://jobicy.test/api/v2/remote-jobs",
                    Industry = industry,
                    MinIntervalMs = 0
                }
            }),
            new NoOpThrottle(),
            NullLogger<JobicyJobSource>.Instance);

    private static JobQuery Query(GeoTarget geo, string term = "Senior .NET Developer") => new()
    {
        Family = "Senior .NET",
        Term = term,
        Geo = geo,
        MaxResults = 25
    };

    [Fact]
    public async Task ExecuteQueryAsync_MapsPayloadAndCountsTheCall()
    {
        var handler = new RecordingHandler(Payload);
        var result = await Create(handler).ExecuteQueryAsync(Query(GeoTarget.Europe));

        result.ApiCalls.Should().Be(1);
        result.ErrorMessage.Should().BeNull();
        var job = result.Results.Should().ContainSingle().Subject;
        job.Source.Should().Be("Jobicy");
        job.ExternalId.Should().Be("146259");
        job.Title.Should().Be(".NET Developer");
        job.Company.Should().Be("INNOCV Solutions");
        job.Location.Should().Be("Spain");
        job.WorkMode.Should().Be(WorkMode.Remote);
        job.Description.Should().Contain(".NET").And.NotContain("<p>");
        job.ApplicationUrl.Should().Be("https://jobicy.com/jobs/146259-net-developer");
        job.SalaryMin.Should().Be(50000);
        job.Currency.Should().Be("EUR");
    }

    [Fact]
    public async Task ExecuteQueryAsync_SendsFullTermAsTagAndMapsGeo()
    {
        var handler = new RecordingHandler(Payload);
        await Create(handler).ExecuteQueryAsync(Query(GeoTarget.Europe));

        handler.LastUrl.Should().Contain("tag=senior%20.net%20developer");
        handler.LastUrl.Should().Contain("geo=europe");
        handler.LastUrl.Should().Contain("industry=dev");
        handler.LastUrl.Should().Contain("count=25");
    }

    [Fact]
    public async Task WorldwideQuery_OmitsGeoParameter()
    {
        var handler = new RecordingHandler(Payload);
        await Create(handler).ExecuteQueryAsync(Query(GeoTarget.Worldwide));

        handler.LastUrl.Should().NotContain("geo=");
    }

    [Fact]
    public async Task RateLimited_ReturnsEmptyWithoutThrowing()
    {
        var handler = new RecordingHandler("{}", HttpStatusCode.TooManyRequests);
        var result = await Create(handler).ExecuteQueryAsync(Query(GeoTarget.Europe));

        result.Results.Should().BeEmpty();
        result.ErrorMessage.Should().Contain("429");
    }

    [Fact]
    public void Supports_CoversRemoteScopesJobicyActuallyIndexes()
    {
        var sut = Create(new RecordingHandler(Payload));

        sut.Supports(GeoTarget.Worldwide).Should().BeTrue();
        sut.Supports(GeoTarget.Europe).Should().BeTrue();
        sut.Supports(GeoTarget.Emea).Should().BeTrue();
        sut.Supports(GeoTarget.ForCountry("Germany")).Should().BeTrue();
        // No GCC coverage upstream, so the planner must not route GCC queries here.
        sut.Supports(GeoTarget.ForGcc("United Arab Emirates")).Should().BeFalse();
        sut.Supports(GeoTarget.ForCountry("Kazakhstan")).Should().BeFalse();
    }

    [Fact]
    public void BuildRequestKey_IsStableForIdenticalUpstreamRequests()
    {
        var sut = Create(new RecordingHandler(Payload));

        sut.BuildRequestKey(Query(GeoTarget.Europe))
            .Should().Be(sut.BuildRequestKey(Query(GeoTarget.Europe)));
        sut.BuildRequestKey(Query(GeoTarget.Europe))
            .Should().NotBe(sut.BuildRequestKey(Query(GeoTarget.Emea)));
    }

    private sealed class RecordingHandler : HttpMessageHandler
    {
        private readonly string _json;
        private readonly HttpStatusCode _status;

        public RecordingHandler(string json, HttpStatusCode status = HttpStatusCode.OK)
        {
            _json = json;
            _status = status;
        }

        public string LastUrl { get; private set; } = string.Empty;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            LastUrl = request.RequestUri!.OriginalString;
            return Task.FromResult(new HttpResponseMessage(_status)
            {
                Content = new StringContent(_json, Encoding.UTF8, "application/json")
            });
        }
    }
}

internal sealed class NoOpThrottle : IJobSourceThrottle
{
    public Task WaitAsync(string source, TimeSpan minimumInterval, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;
}
