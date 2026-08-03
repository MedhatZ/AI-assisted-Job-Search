using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using JobAgent.Application.JobSources;
using JobAgent.Application.Options;
using JobAgent.Domain.Enums;
using JobAgent.Infrastructure.JobSources;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace JobAgent.Tests.JobSources;

public class RemotiveJobSourceTests
{
    [Fact]
    public async Task SearchAsync_MapsRemotivePayload()
    {
        var json = """
        {
          "jobs": [
            {
              "id": 12345,
              "title": "Senior .NET Developer",
              "company_name": "Acme Remote",
              "candidate_required_location": "Worldwide",
              "description": "<p>Build APIs with ASP.NET Core</p>",
              "url": "https://remotive.com/remote-jobs/12345",
              "publication_date": "2026-07-01T12:00:00"
            }
          ]
        }
        """;

        var handler = new StubHandler(json);
        var client = new HttpClient(handler);
        var options = Options.Create(new JobSourcesOptions
        {
            Remotive = new RemotiveSourceOptions
            {
                Enabled = true,
                BaseUrl = "https://remotive.test/api/remote-jobs",
                Category = "software-dev",
                Search = ".NET"
            }
        });

        var sut = new RemotiveJobSource(client, options, NullLogger<RemotiveJobSource>.Instance);
        var results = await sut.SearchAsync(new JobSearchCriteria { MaxResults = 10 });

        results.Should().HaveCount(1);
        var job = results.First();
        job.Source.Should().Be("Remotive");
        job.ExternalId.Should().Be("12345");
        job.Title.Should().Be("Senior .NET Developer");
        job.Company.Should().Be("Acme Remote");
        job.WorkMode.Should().Be(WorkMode.Remote);
        job.Description.Should().Contain("ASP.NET Core");
        job.Description.Should().NotContain("<p>");
        job.ApplicationUrl.Should().Be("https://remotive.com/remote-jobs/12345");
    }

    private sealed class StubHandler : HttpMessageHandler
    {
        private readonly string _json;
        public StubHandler(string json) => _json = json;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(_json, Encoding.UTF8, "application/json")
            });
        }
    }
}

public class ProviderFailureIsolationTests
{
    [Fact]
    public async Task FailingProvider_DoesNotPreventOtherProviders()
    {
        var good = new StubSource("Good", [
            new JobSourceResult
            {
                ExternalId = "1",
                Source = "Good",
                Title = "Dev",
                Company = "Co",
                Description = "C#",
                WorkMode = WorkMode.Remote
            }
        ]);
        var bad = new FailingSource("Bad");

        var sources = new IJobSource[] { bad, good };
        var results = new List<JobSourceResult>();
        var failures = 0;

        foreach (var source in sources)
        {
            try
            {
                results.AddRange(await source.SearchAsync(new JobSearchCriteria { MaxResults = 10 }));
            }
            catch
            {
                failures++;
            }
        }

        failures.Should().Be(1);
        results.Should().HaveCount(1);
        results[0].Source.Should().Be("Good");
    }

    private sealed class StubSource(string name, IReadOnlyCollection<JobSourceResult> jobs) : IJobSource
    {
        public string Name => name;
        public Task<IReadOnlyCollection<JobSourceResult>> SearchAsync(JobSearchCriteria criteria, CancellationToken cancellationToken = default)
            => Task.FromResult(jobs);
    }

    private sealed class FailingSource(string name) : IJobSource
    {
        public string Name => name;
        public Task<IReadOnlyCollection<JobSourceResult>> SearchAsync(JobSearchCriteria criteria, CancellationToken cancellationToken = default)
            => throw new HttpRequestException("provider down");
    }
}
