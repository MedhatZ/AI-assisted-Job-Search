using System.Text.Json;
using FluentAssertions;
using JobAgent.Application.Ai;
using JobAgent.Application.JobSources;
using JobAgent.Application.Matching;
using JobAgent.Application.Normalization;
using JobAgent.Application.Options;
using JobAgent.Application.Services;
using JobAgent.Domain.Entities;
using JobAgent.Domain.Enums;
using JobAgent.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace JobAgent.Tests.JobSources;

public class DiscoveryOrchestrationTests
{
    [Fact]
    public async Task SearchProfileRun_DoesNotExecuteBoardSources()
    {
        await using var db = CreateDb();
        var searchProfile = SeedProfile(db);
        var board = new RecordingBoardSource("Greenhouse");
        var searchable = new RecordingSearchableSource("Jobicy", _ => [DotNetJob("j-1")]);
        var sut = CreateService(db, [board], [searchable]);

        await sut.DiscoverAsync(
            new JobSearchCriteria { SearchProfileId = searchProfile.Id, MaxResults = 25 },
            DiscoveryTrigger.Scheduled);

        board.Calls.Should().Be(0);
        searchable.Queries.Should().NotBeEmpty();
    }

    [Fact]
    public async Task GeneralRun_DoesNotExecuteBoardSources()
    {
        await using var db = CreateDb();
        SeedProfile(db);
        var board = new RecordingBoardSource("Greenhouse");
        var searchable = new RecordingSearchableSource("Jobicy", _ => [DotNetJob("j-1")]);
        var sut = CreateService(db, [board], [searchable]);

        await sut.DiscoverAsync(DiscoveryTrigger.Manual);

        board.Calls.Should().Be(0);
        searchable.Queries.Should().NotBeEmpty();
    }

    [Fact]
    public async Task TargetCompanyRun_ExecutesBoardSource()
    {
        await using var db = CreateDb();
        SeedProfile(db);
        var board = new RecordingBoardSource("Greenhouse");
        var sut = CreateService(db, [board], []);

        await sut.DiscoverAsync(
            new JobSearchCriteria { BoardToken = "gitlab", MaxResults = 25 },
            DiscoveryTrigger.Manual);

        board.Calls.Should().Be(1);
    }

    [Fact]
    public async Task RepeatedResultsAcrossQueries_AreDiscardedBeforeRelevance()
    {
        await using var db = CreateDb();
        SeedProfile(db);
        // Every query returns the same posting, as a tag-based source would.
        var searchable = new RecordingSearchableSource("Jobicy", _ => [DotNetJob("j-1")]);
        var sut = CreateService(db, [], [searchable]);

        var summary = await sut.DiscoverAsync(DiscoveryTrigger.Manual);

        summary.NewJobs.Should().Be(1);
        searchable.Queries.Count.Should().BeGreaterThan(1);

        var run = await db.DiscoveryRuns.Include(r => r.QueryRuns).SingleAsync();
        run.DuplicatesPreRelevance.Should().Be(searchable.Queries.Count - 1);
        run.Duplicates.Should().Be(0);
        run.QueryRuns.Count(q => q.UniqueNew == 1).Should().Be(1);
        (await db.Jobs.CountAsync()).Should().Be(1);
    }

    [Fact]
    public async Task IdenticalUpstreamRequests_AreExecutedOnce()
    {
        await using var db = CreateDb();
        SeedProfile(db);
        // A source whose request key ignores the term collapses the whole plan onto one call per geo.
        var searchable = new RecordingSearchableSource("Jobicy", _ => [DotNetJob("j-1")])
        {
            RequestKeyIgnoresTerm = true
        };
        var sut = CreateService(db, [], [searchable]);

        await sut.DiscoverAsync(DiscoveryTrigger.Manual);

        var run = await db.DiscoveryRuns.Include(r => r.QueryRuns).SingleAsync();
        var distinctGeos = run.QueryRuns.Select(q => q.GeoLabel).Distinct().Count();

        // Every planned query is still recorded in the funnel...
        run.QueryRuns.Count.Should().BeGreaterThan(distinctGeos);
        // ...but only one upstream call per distinct request key was made.
        searchable.ExecutedCalls.Should().Be(distinctGeos);
        run.QueryRuns.Sum(q => q.ApiCalls).Should().Be(distinctGeos);
    }

    [Fact]
    public async Task RerunningDiscovery_CreatesNoDuplicateJobs()
    {
        await using var db = CreateDb();
        SeedProfile(db);
        var sut = CreateService(db, [], [new RecordingSearchableSource("Jobicy", _ => [DotNetJob("j-1")])]);

        var first = await sut.DiscoverAsync(DiscoveryTrigger.Manual);
        var second = await sut.DiscoverAsync(DiscoveryTrigger.Manual);

        first.NewJobs.Should().Be(1);
        second.NewJobs.Should().Be(0);
        second.Duplicates.Should().Be(1);
        (await db.Jobs.CountAsync()).Should().Be(1);
    }

    [Fact]
    public async Task Funnel_TracksStackEvidenceAndGeoEligibility()
    {
        await using var db = CreateDb();
        SeedProfile(db);
        var searchable = new RecordingSearchableSource("Jobicy", query =>
            query.Term == "Senior .NET Developer" && query.Geo.Scope == RemoteScope.Europe
                ? [DotNetJob("dotnet-1"), PhpJob("php-1")]
                : []);
        var sut = CreateService(db, [], [searchable]);

        var summary = await sut.DiscoverAsync(DiscoveryTrigger.Manual);

        summary.Found.Should().Be(2);
        summary.NewJobs.Should().Be(2);

        var run = await db.DiscoveryRuns.Include(r => r.ProviderRuns).SingleAsync();
        run.DotNetEvidence.Should().Be(1);
        run.GeoEligible.Should().Be(2);
        run.RelevantCount.Should().Be(1);

        var provider = run.ProviderRuns.Should().ContainSingle().Subject;
        provider.SourceKind.Should().Be("Searchable");
        provider.ProviderName.Should().Be("Jobicy");
        provider.Found.Should().Be(2);
        provider.DotNetEvidence.Should().Be(1);
        provider.Relevant.Should().Be(1);
        provider.QueriesExecuted.Should().BeGreaterThan(1);
    }

    private static JobSourceResult DotNetJob(string id) => new()
    {
        ExternalId = id,
        Source = "Jobicy",
        Title = "Senior .NET Developer",
        Company = "Contoso",
        Location = "Remote Europe",
        WorkMode = WorkMode.Remote,
        Description = "Build services with C#, ASP.NET Core, Entity Framework Core, SQL Server and Azure. " +
                      "Remote within Europe. 10+ years of experience with .NET required.",
        ApplicationUrl = $"https://jobicy.test/{id}"
    };

    private static JobSourceResult PhpJob(string id) => new()
    {
        ExternalId = id,
        Source = "Jobicy",
        Title = "Senior PHP Developer",
        Company = "Contoso",
        Location = "Remote Europe",
        WorkMode = WorkMode.Remote,
        Description = "Laravel and Symfony shop. PHP 8, MySQL. Remote within Europe.",
        ApplicationUrl = $"https://jobicy.test/{id}"
    };

    private static AppDbContext CreateDb() =>
        new(new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options);

    private static JobSearchProfile SeedProfile(AppDbContext db)
    {
        var skills = new[] { "C#", "ASP.NET Core", "SQL Server" }
            .Select(n => new Skill { Id = Guid.NewGuid(), Name = n, NormalizedName = TechnologyNormalizer.Normalize(n) })
            .ToList();
        db.Skills.AddRange(skills);

        var profile = new CandidateProfile
        {
            Id = Guid.NewGuid(),
            FullName = "Alex Developer",
            CurrentTitle = "Senior .NET Developer",
            YearsOfExperience = 20,
            PreferredWorkMode = WorkMode.Remote,
            PreferredLocations = ["Remote", "Europe", "Germany"],
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        db.CandidateProfiles.Add(profile);
        foreach (var skill in skills)
        {
            db.CandidateSkills.Add(new CandidateSkill
            {
                CandidateProfileId = profile.Id,
                SkillId = skill.Id,
                Skill = skill,
                IsCore = true,
                YearsOfExperience = 15,
                ProficiencyLevel = ProficiencyLevel.Expert
            });
        }

        var searchProfile = new JobSearchProfile
        {
            Id = Guid.NewGuid(),
            Name = "Senior .NET",
            Enabled = true,
            Priority = 100,
            TitlesJson = JsonSerializer.Serialize(new[] { "Senior .NET Developer" }),
            RequiredSkillsJson = JsonSerializer.Serialize(new[] { "C#", ".NET" }),
            ExcludedKeywordsJson = JsonSerializer.Serialize(new[] { "iOS" }),
            LocationsJson = JsonSerializer.Serialize(new[] { "Remote", "Europe", "Germany" }),
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        db.JobSearchProfiles.Add(searchProfile);
        db.SaveChanges();
        return searchProfile;
    }

    private static JobDiscoveryService CreateService(
        AppDbContext db,
        IJobSource[] jobSources,
        ISearchableJobSource[] searchableSources)
    {
        var matchingOptions = Options.Create(new MatchingOptions { ApplyThreshold = 85, ReviewThreshold = 70 });
        var hybrid = new HybridMatchingService(matchingOptions, new PassthroughMatchingConfig(matchingOptions.Value));

        return new JobDiscoveryService(
            jobSources,
            searchableSources,
            new SearchQueryPlanner(),
            new JobNormalizer(),
            new DuplicateDetectionService(db),
            new JobMatchingService(matchingOptions, new PassthroughMatchingConfig(matchingOptions.Value)),
            hybrid,
            new JobMatchHybridService(hybrid, db),
            new ThrowingAiAnalyzer(),
            db,
            new AlwaysHealthy(),
            new EmptyBoardCatalog(),
            new JobRelevanceEvaluator(),
            Options.Create(new JobDiscoveryOptions { MaxResults = 25, MaxQueriesPerRun = 40, MaxResultsPerQuery = 25 }),
            Options.Create(new AiOptions { Enabled = false }),
            NullLogger<JobDiscoveryService>.Instance);
    }

    private sealed class RecordingSearchableSource(string name, Func<JobQuery, IReadOnlyCollection<JobSourceResult>> respond)
        : ISearchableJobSource
    {
        public string Name => name;
        public List<JobQuery> Queries { get; } = [];
        public int ExecutedCalls { get; private set; }
        public bool RequestKeyIgnoresTerm { get; init; }

        public bool Supports(GeoTarget geo) => true;

        public string BuildRequestKey(JobQuery query) =>
            RequestKeyIgnoresTerm ? query.Geo.Label : $"{query.Term}|{query.Geo.Label}";

        public Task<SourceQueryResult> ExecuteQueryAsync(JobQuery query, CancellationToken cancellationToken = default)
        {
            Queries.Add(query);
            ExecutedCalls++;
            return Task.FromResult(new SourceQueryResult(respond(query), 1, "stub"));
        }
    }

    private sealed class RecordingBoardSource(string name) : IBoardJobSource
    {
        public string Name => name;
        public int Calls { get; private set; }

        public Task<IReadOnlyCollection<JobSourceResult>> SearchAsync(
            JobSearchCriteria criteria,
            CancellationToken cancellationToken = default)
        {
            Calls++;
            return Task.FromResult<IReadOnlyCollection<JobSourceResult>>([]);
        }
    }

    private sealed class AlwaysHealthy : Application.Interfaces.IJobSourceHealthService
    {
        public Task<bool> IsAvailableAsync(string sourceName, CancellationToken cancellationToken = default) =>
            Task.FromResult(true);

        public Task RecordSuccessAsync(string sourceName, int jobsReturned, long durationMs, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task RecordFailureAsync(string sourceName, string error, long durationMs, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task<IReadOnlyList<JobSourceHealthRecord>> ListAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<JobSourceHealthRecord>>([]);
    }

    private sealed class EmptyBoardCatalog : IAtsBoardCatalog
    {
        public Task<IReadOnlyList<AtsBoardRef>> GetBoardsAsync(string provider, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<AtsBoardRef>>([]);
    }

    private sealed class ThrowingAiAnalyzer : IJobAiAnalyzer
    {
        public Task<JobAiAnalysisResult> AnalyzeAsync(
            CandidateProfileContext candidate,
            JobContext job,
            CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("AI must not run when disabled.");
    }

    private sealed class PassthroughMatchingConfig(MatchingOptions options) : IMatchingConfigurationProvider
    {
        public Task<MatchingOptions> GetActiveAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(options);

        public MatchingOptions PeekActiveOrFallback() => options;
        public Guid? ActiveVersionId => null;
        public void Invalidate() { }
    }
}
