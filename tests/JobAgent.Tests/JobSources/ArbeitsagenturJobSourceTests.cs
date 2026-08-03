using System.Net;
using System.Text;
using FluentAssertions;
using JobAgent.Application.JobSources;
using JobAgent.Application.Options;
using JobAgent.Infrastructure.JobSources;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace JobAgent.Tests.JobSources;

public class ArbeitsagenturJobSourceTests
{
    private const string SearchPayload = """
    {
      "stellenangebote": [
        {
          "beruf": "Softwareentwickler/in",
          "titel": ".NET Entwickler (m/w/d)",
          "refnr": "13836-4814271949-S",
          "arbeitsort": { "plz": "82205", "ort": "Gilching", "region": "Bayern", "land": "Deutschland" },
          "arbeitgeber": "JeGa Consulting GmbH",
          "aktuelleVeroeffentlichungsdatum": "2026-05-14"
        }
      ],
      "maxErgebnisse": 180
    }
    """;

    private const string DetailPayload = """
    {
      "stellenangebotsTitel": ".NET Entwickler (m/w/d)",
      "stellenangebotsBeschreibung": "Erfahrung mit .NET und C#. Kenntnisse in SQL und Azure."
    }
    """;

    private static ArbeitsagenturJobSource Create(RoutingHandler handler, int detailBudget = 10) =>
        new(
            new HttpClient(handler),
            Options.Create(new JobSourcesOptions
            {
                Arbeitsagentur = new ArbeitsagenturSourceOptions
                {
                    Enabled = true,
                    BaseUrl = "https://arbeitsagentur.test/jobboerse/jobsuche-service",
                    ApiKey = "jobboerse-jobsuche",
                    MaxDetailFetchesPerQuery = detailBudget,
                    MinIntervalMs = 0
                }
            }),
            new NoOpThrottle(),
            NullLogger<ArbeitsagenturJobSource>.Instance);

    private static JobQuery Query(GeoTarget geo, string term = "Senior .NET Developer") => new()
    {
        Family = "Senior .NET",
        Term = term,
        Geo = geo,
        TermVariants = SearchQueryPlanner.BuildVariants(term),
        MaxResults = 25
    };

    [Fact]
    public async Task ExecuteQueryAsync_MapsGermanPostingWithDescription()
    {
        var handler = new RoutingHandler(SearchPayload, DetailPayload);
        var result = await Create(handler).ExecuteQueryAsync(Query(GeoTarget.ForCountry("Germany")));

        var job = result.Results.Should().ContainSingle().Subject;
        job.Source.Should().Be("Arbeitsagentur");
        job.ExternalId.Should().Be("13836-4814271949-S");
        job.Title.Should().Be(".NET Entwickler (m/w/d)");
        job.Company.Should().Be("JeGa Consulting GmbH");
        job.Location.Should().Be("Gilching, Bayern, Germany");
        job.Description.Should().Contain("C#");
        job.ApplicationUrl.Should().Contain("arbeitsagentur.de/jobsuche/jobdetail/");
        // One search plus one detail fetch.
        result.ApiCalls.Should().Be(2);
    }

    [Fact]
    public async Task ExecuteQueryAsync_TranslatesTermToGermanAndOmitsCountryWideLocation()
    {
        var handler = new RoutingHandler(SearchPayload, DetailPayload);
        await Create(handler).ExecuteQueryAsync(Query(GeoTarget.ForCountry("Germany")));

        handler.SearchUrls.Should().ContainSingle();
        handler.SearchUrls[0].Should().Contain("was=Senior%20.NET%20Entwickler");
        handler.SearchUrls[0].Should().NotContain("wo=");
    }

    [Fact]
    public async Task CityScopedGeo_SendsLocationAndRadius()
    {
        var handler = new RoutingHandler(SearchPayload, DetailPayload);
        await Create(handler).ExecuteQueryAsync(Query(GeoTarget.ForCountry("Germany", "Berlin")));

        handler.SearchUrls[0].Should().Contain("wo=Berlin");
        handler.SearchUrls[0].Should().Contain("umkreis=50");
    }

    [Fact]
    public async Task DetailBudgetZero_StillReturnsJobsUsingTitleFallback()
    {
        var handler = new RoutingHandler(SearchPayload, DetailPayload);
        var result = await Create(handler, detailBudget: 0).ExecuteQueryAsync(Query(GeoTarget.ForCountry("Germany")));

        handler.DetailUrls.Should().BeEmpty();
        result.ApiCalls.Should().Be(1);
        result.Results.Should().ContainSingle().Which.Description.Should().Contain("Softwareentwickler");
    }

    [Fact]
    public async Task EmptyFirstTerm_FallsBackToTheNextVariant()
    {
        var handler = new RoutingHandler("""{ "stellenangebote": [], "maxErgebnisse": 0 }""", DetailPayload);
        var result = await Create(handler).ExecuteQueryAsync(Query(GeoTarget.ForCountry("Germany"), "Senior C# Developer"));

        // German phrasing first, then the CSharp and .NET spelling variants.
        handler.SearchUrls.Should().HaveCount(3);
        handler.SearchUrls[0].Should().Contain("Senior%20C%23%20Entwickler");
        handler.SearchUrls[1].Should().Contain("Senior%20CSharp%20Entwickler");
        handler.SearchUrls[2].Should().Contain("Senior%20.NET%20Entwickler");
        result.Results.Should().BeEmpty();
    }

    [Fact]
    public void Supports_GermanyOnly()
    {
        var sut = Create(new RoutingHandler(SearchPayload, DetailPayload));

        sut.Supports(GeoTarget.ForCountry("Germany")).Should().BeTrue();
        sut.Supports(GeoTarget.ForCountry("Germany", "Berlin")).Should().BeTrue();
        sut.Supports(GeoTarget.Europe).Should().BeFalse();
        sut.Supports(GeoTarget.Emea).Should().BeFalse();
        sut.Supports(GeoTarget.Worldwide).Should().BeFalse();
        sut.Supports(GeoTarget.ForGcc("Qatar")).Should().BeFalse();
    }

    [Fact]
    public void BuildRequestKey_CollapsesSynonymTermsOntoOneUpstreamCall()
    {
        var sut = Create(new RoutingHandler(SearchPayload, DetailPayload));
        var germany = GeoTarget.ForCountry("Germany");

        sut.BuildRequestKey(Query(germany, "Senior .NET Developer"))
            .Should().Be(sut.BuildRequestKey(Query(germany, "Senior .NET Engineer")));
        sut.BuildRequestKey(Query(germany, "Principal .NET Engineer"))
            .Should().Be(sut.BuildRequestKey(Query(germany, "Staff .NET Engineer")));
        sut.BuildRequestKey(Query(germany, ".NET Team Lead"))
            .Should().Be(sut.BuildRequestKey(Query(germany, "Tech Lead .NET")));
    }

    [Theory]
    [InlineData("Senior .NET Developer", "Senior .NET Entwickler")]
    [InlineData("Backend .NET Engineer", "Backend .NET Entwickler")]
    [InlineData(".NET Architect", ".NET Architekt")]
    [InlineData("Software Architect .NET", ".NET Architekt")]
    [InlineData("Senior Full Stack .NET Developer", "Senior Fullstack .NET Entwickler")]
    [InlineData("ASP.NET Core Developer", "ASP.NET Core Entwickler")]
    public void GermanTermMapper_ProducesGermanPhrasing(string input, string expected) =>
        GermanTermMapper.ToGermanQuery(input).Should().Be(expected);

    private sealed class RoutingHandler : HttpMessageHandler
    {
        private readonly string _search;
        private readonly string _detail;

        public RoutingHandler(string search, string detail)
        {
            _search = search;
            _detail = detail;
        }

        public List<string> SearchUrls { get; } = [];
        public List<string> DetailUrls { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var url = request.RequestUri!.OriginalString;
            request.Headers.TryGetValues("X-API-Key", out var keys);
            keys.Should().NotBeNull();

            var isDetail = url.Contains("/jobdetails/", StringComparison.Ordinal);
            if (isDetail)
            {
                DetailUrls.Add(url);
            }
            else
            {
                SearchUrls.Add(url);
            }

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(isDetail ? _detail : _search, Encoding.UTF8, "application/json")
            });
        }
    }
}
