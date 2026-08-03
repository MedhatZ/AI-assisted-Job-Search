using System.Diagnostics;
using JobAgent.Application.Ai;
using JobAgent.Application.Common;
using JobAgent.Application.DTOs;
using JobAgent.Application.Interfaces;
using JobAgent.Application.JobSources;
using JobAgent.Application.Matching;
using JobAgent.Application.Options;
using JobAgent.Domain.Entities;
using JobAgent.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ApplicationEntity = JobAgent.Domain.Entities.Application;

namespace JobAgent.Application.Services;

public sealed class JobDiscoveryService : IJobDiscoveryService
{
    private static readonly SemaphoreSlim DiscoveryLock = new(1, 1);

    private readonly IEnumerable<IJobSource> _jobSources;
    private readonly IEnumerable<ISearchableJobSource> _searchableSources;
    private readonly ISearchQueryPlanner _queryPlanner;
    private readonly IJobNormalizer _normalizer;
    private readonly IDuplicateDetectionService _duplicateDetection;
    private readonly IJobMatchingService _matchingService;
    private readonly IHybridMatchingService _hybridMatching;
    private readonly IJobMatchHybridService _jobMatchHybrid;
    private readonly IJobAiAnalyzer _aiAnalyzer;
    private readonly IAppDbContext _db;
    private readonly IJobSourceHealthService _health;
    private readonly IAtsBoardCatalog _boardCatalog;
    private readonly IJobRelevanceEvaluator _relevanceEvaluator;
    private readonly JobDiscoveryOptions _options;
    private readonly AiOptions _aiOptions;
    private readonly ILogger<JobDiscoveryService> _logger;

    public JobDiscoveryService(
        IEnumerable<IJobSource> jobSources,
        IEnumerable<ISearchableJobSource> searchableSources,
        ISearchQueryPlanner queryPlanner,
        IJobNormalizer normalizer,
        IDuplicateDetectionService duplicateDetection,
        IJobMatchingService matchingService,
        IHybridMatchingService hybridMatching,
        IJobMatchHybridService jobMatchHybrid,
        IJobAiAnalyzer aiAnalyzer,
        IAppDbContext db,
        IJobSourceHealthService health,
        IAtsBoardCatalog boardCatalog,
        IJobRelevanceEvaluator relevanceEvaluator,
        IOptions<JobDiscoveryOptions> options,
        IOptions<AiOptions> aiOptions,
        ILogger<JobDiscoveryService> logger)
    {
        _jobSources = jobSources;
        _searchableSources = searchableSources;
        _queryPlanner = queryPlanner;
        _normalizer = normalizer;
        _duplicateDetection = duplicateDetection;
        _matchingService = matchingService;
        _hybridMatching = hybridMatching;
        _jobMatchHybrid = jobMatchHybrid;
        _aiAnalyzer = aiAnalyzer;
        _db = db;
        _health = health;
        _boardCatalog = boardCatalog;
        _relevanceEvaluator = relevanceEvaluator;
        _options = options.Value;
        _aiOptions = aiOptions.Value;
        _logger = logger;
    }

    public Task<DiscoverJobsSummaryDto> DiscoverAsync(CancellationToken cancellationToken = default)
        => DiscoverAsync(DiscoveryTrigger.Manual, cancellationToken);

    public async Task<DiscoverJobsSummaryDto> DiscoverAsync(
        DiscoveryTrigger triggeredBy,
        CancellationToken cancellationToken = default)
    {
        var profile = await _db.CandidateProfiles
            .AsNoTracking()
            .OrderBy(p => p.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException("Candidate profile not found. Create a profile before discovering jobs.");

        var criteria = new JobSearchCriteria
        {
            Keywords = _options.Keywords,
            Locations = profile.PreferredLocations,
            WorkMode = profile.PreferredWorkMode,
            MinimumSalary = profile.MinimumSalary,
            MaxResults = _options.MaxResults,
            PrefetchFullBoard = true
        };

        return await DiscoverAsync(criteria, triggeredBy, cancellationToken);
    }

    public async Task<DiscoverJobsSummaryDto> DiscoverAsync(
        JobSearchCriteria criteria,
        DiscoveryTrigger triggeredBy,
        CancellationToken cancellationToken = default)
    {
        if (!await DiscoveryLock.WaitAsync(0, cancellationToken))
        {
            throw new ConflictException("A discovery run is already in progress.");
        }

        var runId = Guid.NewGuid();
        _logger.LogInformation("DiscoveryStarted {DiscoveryRunId} Trigger={Trigger}", runId, triggeredBy);

        try
        {
            return await ExecuteDiscoveryAsync(runId, triggeredBy, criteria, cancellationToken);
        }
        finally
        {
            DiscoveryLock.Release();
        }
    }

    private async Task<DiscoverJobsSummaryDto> ExecuteDiscoveryAsync(
        Guid runId,
        DiscoveryTrigger triggeredBy,
        JobSearchCriteria criteria,
        CancellationToken cancellationToken)
    {
        var profile = await _db.CandidateProfiles
            .Include(p => p.Skills)
            .ThenInclude(s => s.Skill)
            .OrderBy(p => p.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException("Candidate profile not found. Create a profile before discovering jobs.");

        var run = new DiscoveryRun
        {
            Id = runId,
            StartedAt = DateTime.UtcNow,
            Status = DiscoveryRunStatus.Running,
            TriggeredBy = triggeredBy
        };
        _db.DiscoveryRuns.Add(run);
        await _db.SaveChangesAsync(cancellationToken);

        var searchProfiles = await _db.JobSearchProfiles.AsNoTracking()
            .Where(p => p.Enabled)
            .ToListAsync(cancellationToken);

        var ctx = new DiscoveryContext(run, profile, searchProfiles, criteria);

        var isTargetCompanyRun = !string.IsNullOrWhiteSpace(criteria.BoardToken);
        var isSearchProfileRun = criteria.SearchProfileId is not null;

        if (!isTargetCompanyRun)
        {
            await RunSearchableSourcesAsync(ctx, cancellationToken);
        }

        // ATS boards run only for an explicit Target Company board token — never as a global catalog crawl.
        await RunCatalogSourcesAsync(
            ctx,
            includeBoards: isTargetCompanyRun,
            includeFeeds: !isTargetCompanyRun && !isSearchProfileRun,
            cancellationToken);

        var aiAnalyzed = await RunAiPassAsync(ctx, cancellationToken);
        return await FinalizeRunAsync(ctx, aiAnalyzed, cancellationToken);
    }

    private async Task RunSearchableSourcesAsync(DiscoveryContext ctx, CancellationToken cancellationToken)
    {
        var sources = _searchableSources.AsEnumerable();
        if (ctx.Criteria.AllowedSources.Count > 0)
        {
            sources = sources.Where(s => ctx.Criteria.AllowedSources.Contains(s.Name, StringComparer.OrdinalIgnoreCase));
        }

        var searchable = sources.ToList();
        if (searchable.Count == 0)
        {
            return;
        }

        var plan = _queryPlanner.Plan(
            ctx.Profile,
            ctx.SearchProfiles,
            ctx.Criteria.SearchProfileId,
            _options.MaxQueriesPerRun,
            _options.MaxResultsPerQuery);

        _logger.LogInformation(
            "QueryPlanBuilt {DiscoveryRunId} Queries={Queries} Geos={Geos} RejectedTerms={Rejected}",
            ctx.Run.Id,
            plan.Queries.Count,
            string.Join(" | ", plan.GeoTargets.Select(g => g.Label)),
            plan.RejectedTerms.Count);

        foreach (var rejected in plan.RejectedTerms)
        {
            _logger.LogInformation("QueryTermRejected {DiscoveryRunId} Term={Term}", ctx.Run.Id, rejected);
        }

        if (plan.Queries.Count == 0)
        {
            ctx.Errors.Add("Query planner produced no stack-qualified queries.");
            return;
        }

        // Identical upstream requests are executed once per run: many terms collapse onto the same
        // call after source-specific normalisation.
        var responseCache = new Dictionary<string, SourceQueryResult>(StringComparer.Ordinal);

        foreach (var source in searchable)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var funnel = ctx.Funnel(source.Name, "Searchable");

            if (!await _health.IsAvailableAsync(source.Name, cancellationToken))
            {
                _logger.LogWarning("ProviderCircuitOpen {DiscoveryRunId} Provider={Provider}", ctx.Run.Id, source.Name);
                funnel.Failed = true;
                funnel.Error = "Circuit open";
                ctx.Errors.Add($"{source.Name}: circuit open");
                continue;
            }

            var providerRun = new DiscoveryProviderRun
            {
                Id = Guid.NewGuid(),
                DiscoveryRunId = ctx.Run.Id,
                ProviderName = source.Name,
                SourceKind = "Searchable",
                StartedAt = DateTime.UtcNow
            };
            _db.DiscoveryProviderRuns.Add(providerRun);
            await _db.SaveChangesAsync(cancellationToken);

            var sw = Stopwatch.StartNew();
            var supported = plan.Queries
                .Where(q => source.Supports(q.Geo))
                .Take(Math.Max(1, _options.MaxQueriesPerSource))
                .ToList();

            if (supported.Count == 0)
            {
                funnel.Error = $"{source.Name} covers none of the planned geographies.";
                _logger.LogInformation(
                    "ProviderGeoUnsupported {DiscoveryRunId} Provider={Provider} Geos={Geos}",
                    ctx.Run.Id, source.Name, string.Join(" | ", plan.GeoTargets.Select(g => g.Label)));
            }

            foreach (var query in supported)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var queryRun = new DiscoveryQueryRun
                {
                    Id = Guid.NewGuid(),
                    DiscoveryRunId = ctx.Run.Id,
                    ProviderName = source.Name,
                    Family = query.Family,
                    Term = query.Term,
                    GeoLabel = query.Geo.Label,
                    SearchProfileId = query.SearchProfileId,
                    ProfileName = query.ProfileName,
                    StartedAt = DateTime.UtcNow
                };

                var querySw = Stopwatch.StartNew();
                SourceQueryResult result;
                var cacheKey = $"{source.Name}|{source.BuildRequestKey(query)}";
                if (responseCache.TryGetValue(cacheKey, out var cached))
                {
                    result = cached with { ApiCalls = 0 };
                }
                else
                {
                    result = await source.ExecuteQueryAsync(query, cancellationToken);
                    responseCache[cacheKey] = result;
                }

                querySw.Stop();

                queryRun.Fetched = result.Results.Count;
                queryRun.ApiCalls = result.ApiCalls;
                queryRun.DurationMs = querySw.ElapsedMilliseconds;
                queryRun.Failed = result.ErrorMessage is not null;
                queryRun.ErrorMessage = result.ErrorMessage;

                funnel.Fetched += result.Results.Count;
                funnel.ApiCalls += result.ApiCalls;
                funnel.Queries++;
                ctx.TotalFound += result.Results.Count;
                ctx.ApiCalls += result.ApiCalls;
                ctx.QueriesExecuted++;

                if (result.ErrorMessage is not null)
                {
                    funnel.Error = result.ErrorMessage;
                    ctx.Errors.Add($"{source.Name} [{query.Term} / {query.Geo.Label}]: {result.ErrorMessage}");
                }

                foreach (var item in result.Results)
                {
                    await IngestAsync(ctx, item, funnel, queryRun, query.SearchProfileId, null, query.ExcludedKeywords, cancellationToken);
                }

                _db.DiscoveryQueryRuns.Add(queryRun);
                await _db.SaveChangesAsync(cancellationToken);

                _logger.LogInformation(
                    "QueryFunnel {DiscoveryRunId} Provider={Provider} Family={Family} Term={Term} Geo={Geo} Fetched={Fetched} UniqueNew={UniqueNew} DotNet={DotNet} GeoEligible={GeoEligible} Relevant={Relevant} ApiCalls={ApiCalls} DurationMs={DurationMs}",
                    ctx.Run.Id, source.Name, query.Family, query.Term, query.Geo.Label,
                    queryRun.Fetched, queryRun.UniqueNew, queryRun.DotNetEvidence,
                    queryRun.GeoEligible, queryRun.Relevant, queryRun.ApiCalls, queryRun.DurationMs);
            }

            sw.Stop();
            funnel.DurationMs = sw.ElapsedMilliseconds;
            funnel.Failed = funnel.Fetched == 0 && funnel.Error is not null;
            ApplyFunnel(providerRun, funnel);
            await _db.SaveChangesAsync(cancellationToken);

            if (funnel.Failed)
            {
                await _health.RecordFailureAsync(source.Name, funnel.Error ?? "Unknown error", sw.ElapsedMilliseconds, cancellationToken);
            }
            else
            {
                await _health.RecordSuccessAsync(source.Name, funnel.Fetched, sw.ElapsedMilliseconds, cancellationToken);
            }
        }
    }

    private async Task RunCatalogSourcesAsync(
        DiscoveryContext ctx,
        bool includeBoards,
        bool includeFeeds,
        CancellationToken cancellationToken)
    {
        var sources = _jobSources
            .Where(s => s is IBoardJobSource ? includeBoards : includeFeeds);

        if (ctx.Criteria.AllowedSources.Count > 0)
        {
            sources = sources.Where(s => ctx.Criteria.AllowedSources.Contains(s.Name, StringComparer.OrdinalIgnoreCase));
        }

        foreach (var source in sources.ToList())
        {
            cancellationToken.ThrowIfCancellationRequested();
            var isBoard = source is IBoardJobSource;
            var funnel = ctx.Funnel(source.Name, isBoard ? "Board" : "Feed");

            if (!await _health.IsAvailableAsync(source.Name, cancellationToken))
            {
                _logger.LogWarning("ProviderCircuitOpen {DiscoveryRunId} Provider={Provider}", ctx.Run.Id, source.Name);
                funnel.Failed = true;
                funnel.Error = "Circuit open";
                ctx.Errors.Add($"{source.Name}: circuit open");
                continue;
            }

            var providerRun = new DiscoveryProviderRun
            {
                Id = Guid.NewGuid(),
                DiscoveryRunId = ctx.Run.Id,
                ProviderName = source.Name,
                SourceKind = isBoard ? "Board" : "Feed",
                StartedAt = DateTime.UtcNow
            };
            _db.DiscoveryProviderRuns.Add(providerRun);
            await _db.SaveChangesAsync(cancellationToken);

            _logger.LogInformation("ProviderStarted {DiscoveryRunId} Provider={Provider}", ctx.Run.Id, source.Name);
            var sw = Stopwatch.StartNew();

            try
            {
                var results = await source.SearchAsync(ctx.Criteria, cancellationToken);
                funnel.Fetched += results.Count;
                ctx.TotalFound += results.Count;
                funnel.ApiCalls += (source as IApiCallReporter)?.LastApiCalls ?? 0;
                ctx.ApiCalls += (source as IApiCallReporter)?.LastApiCalls ?? 0;

                if (results.Count == 0 && isBoard && string.IsNullOrWhiteSpace(ctx.Criteria.BoardToken))
                {
                    var boards = await _boardCatalog.GetBoardsAsync(source.Name, cancellationToken);
                    if (boards.Count == 0)
                    {
                        funnel.Error =
                            $"{source.Name} requires board tokens via Target Companies or JobSources:{source.Name}:Boards. None configured.";
                        _logger.LogWarning(
                            "ProviderSkippedNoBoards {DiscoveryRunId} Provider={Provider}",
                            ctx.Run.Id, source.Name);
                        ctx.Errors.Add(funnel.Error);
                    }
                }

                foreach (var result in results)
                {
                    await IngestAsync(
                        ctx,
                        result,
                        funnel,
                        null,
                        ctx.Criteria.SearchProfileId,
                        ctx.Criteria.TargetCompanyId,
                        ctx.Criteria.ExcludedKeywords,
                        cancellationToken);
                }

                sw.Stop();
                funnel.DurationMs = sw.ElapsedMilliseconds;
                await _health.RecordSuccessAsync(source.Name, funnel.Fetched, sw.ElapsedMilliseconds, cancellationToken);
                _logger.LogInformation(
                    "ProviderCompleted {DiscoveryRunId} Provider={Provider} Found={Found} New={New} Dupes={Dupes}",
                    ctx.Run.Id, source.Name, funnel.Fetched, funnel.UniqueNew, funnel.DuplicatesInCatalog);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                sw.Stop();
                funnel.Failed = true;
                funnel.Error = ex.Message;
                funnel.DurationMs = sw.ElapsedMilliseconds;
                await _health.RecordFailureAsync(source.Name, ex.Message, sw.ElapsedMilliseconds, cancellationToken);
                ctx.Errors.Add($"{source.Name}: {ex.Message}");
                _logger.LogError(ex, "ProviderFailed {DiscoveryRunId} Provider={Provider}", ctx.Run.Id, source.Name);
            }

            ApplyFunnel(providerRun, funnel);
            await _db.SaveChangesAsync(cancellationToken);
        }
    }

    private async Task<IngestOutcome> IngestAsync(
        DiscoveryContext ctx,
        JobSourceResult result,
        SourceFunnel funnel,
        DiscoveryQueryRun? queryRun,
        Guid? searchProfileId,
        Guid? targetCompanyId,
        IReadOnlyList<string> excludedKeywords,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        // Early deduplication: a posting already seen in this run never reaches the database,
        // relevance evaluation or scoring.
        if (!ctx.SeenSourceKeys.Add($"{result.Source}|{result.ExternalId}"))
        {
            ctx.DuplicatesPreRelevance++;
            funnel.DuplicatesPreRelevance++;
            return IngestOutcome.DuplicateInRun;
        }

        var normalized = _normalizer.Normalize(result);
        if (searchProfileId is Guid spId)
        {
            normalized.SearchProfileId = spId;
        }

        if (targetCompanyId is Guid tcId)
        {
            normalized.TargetCompanyId = tcId;
        }

        if (excludedKeywords.Count > 0 &&
            KeywordMatcher.ContainsAnyKeyword($"{normalized.Title} {normalized.Description}", excludedKeywords))
        {
            return IngestOutcome.Excluded;
        }

        if (!ctx.SeenContentHashes.Add(normalized.ContentHash))
        {
            ctx.DuplicatesPreRelevance++;
            funnel.DuplicatesPreRelevance++;
            return IngestOutcome.DuplicateInRun;
        }

        var duplicate = await _duplicateDetection.FindDuplicateAsync(normalized, cancellationToken);
        if (duplicate is not null)
        {
            funnel.DuplicatesInCatalog++;
            ctx.TotalDuplicates++;
            await UpsertOccurrenceAsync(duplicate, normalized, cancellationToken);
            await ApplyFreshnessAndChangeAsync(duplicate, normalized, ctx.Profile, cancellationToken);
            return IngestOutcome.DuplicateInCatalog;
        }

        _db.Jobs.Add(normalized);
        await _db.SaveChangesAsync(cancellationToken);
        await UpsertOccurrenceAsync(normalized, normalized, cancellationToken);
        funnel.UniqueNew++;
        ctx.TotalNew++;
        if (queryRun is not null)
        {
            queryRun.UniqueNew++;
        }

        if (PrimaryStackAnalyzer.HasDotNetPrimaryEvidence(normalized.Title, normalized.Description))
        {
            funnel.DotNetEvidence++;
            ctx.DotNetEvidence++;
            if (queryRun is not null)
            {
                queryRun.DotNetEvidence++;
            }
        }

        if (PrimaryStackAnalyzer.LocationBlockReason(ctx.Profile, normalized) is null)
        {
            funnel.GeoEligible++;
            ctx.GeoEligible++;
            if (queryRun is not null)
            {
                queryRun.GeoEligible++;
            }
        }

        var relevance = _relevanceEvaluator.Evaluate(ctx.Profile, normalized, ctx.SearchProfiles);
        var now = DateTime.UtcNow;

        if (relevance.Status == JobCandidateRelevance.Irrelevant)
        {
            ctx.Irrelevant++;
            _db.JobMatches.Add(new JobMatch
            {
                Id = Guid.NewGuid(),
                JobId = normalized.Id,
                CandidateProfileId = ctx.Profile.Id,
                Score = 0,
                DeterministicScore = 0,
                Decision = MatchDecision.Skip,
                Explanation = $"Irrelevant: {relevance.Reason}",
                MatchingSkills = [],
                MissingSkills = [],
                IsBlocked = true,
                BlockReason = relevance.Reason,
                Relevance = JobCandidateRelevance.Irrelevant,
                RelevanceReason = relevance.Reason,
                IsManualOverride = false,
                CreatedAt = now,
                UpdatedAt = now
            });
            _db.Applications.Add(new ApplicationEntity
            {
                Id = Guid.NewGuid(),
                JobId = normalized.Id,
                CandidateProfileId = ctx.Profile.Id,
                Status = ApplicationStatus.Skipped,
                CreatedAt = now,
                UpdatedAt = now
            });
            await _db.SaveChangesAsync(cancellationToken);
            ctx.Skip++;
            _logger.LogInformation(
                "JobIrrelevant {DiscoveryRunId} JobId={JobId} Reason={Reason}",
                ctx.Run.Id, normalized.Id, relevance.Reason);
            return IngestOutcome.NewIrrelevant;
        }

        ctx.Relevant++;
        funnel.Relevant++;
        if (queryRun is not null)
        {
            queryRun.Relevant++;
        }

        var deterministic = await _matchingService.EvaluateAsync(ctx.Profile, normalized, cancellationToken);
        _logger.LogInformation(
            "DeterministicMatchCompleted {DiscoveryRunId} JobId={JobId} Score={Score} Decision={Decision}",
            ctx.Run.Id, normalized.Id, deterministic.Score, deterministic.Decision);

        // Defer AI: first store deterministic-only hybrid (AI null).
        var hybrid = _hybridMatching.Combine(deterministic, null);
        var match = new JobMatch
        {
            Id = Guid.NewGuid(),
            JobId = normalized.Id,
            CandidateProfileId = ctx.Profile.Id,
            Score = hybrid.FinalScore,
            DeterministicScore = hybrid.DeterministicScore,
            AiFitScore = null,
            AiConfidence = null,
            Decision = hybrid.Decision,
            Explanation = hybrid.Explanation,
            MatchingSkills = hybrid.MatchingSkills.ToList(),
            MissingSkills = hybrid.MissingSkills.ToList(),
            IsBlocked = hybrid.IsBlocked,
            BlockReason = hybrid.BlockReason,
            Relevance = JobCandidateRelevance.Relevant,
            RelevanceReason = relevance.Reason,
            IsManualOverride = false,
            CreatedAt = now,
            UpdatedAt = now
        };
        _db.JobMatches.Add(match);

        _db.Applications.Add(new ApplicationEntity
        {
            Id = Guid.NewGuid(),
            JobId = normalized.Id,
            CandidateProfileId = ctx.Profile.Id,
            Status = MapStatus(hybrid.Decision),
            CreatedAt = now,
            UpdatedAt = now
        });

        await _db.SaveChangesAsync(cancellationToken);
        CountDecision(hybrid.Decision, ctx);

        if (IsAiEligible(deterministic, normalized))
        {
            funnel.AiCandidates++;
            ctx.PendingAi.Add((normalized, match, deterministic));
        }

        return IngestOutcome.NewRelevant;
    }

    private async Task<int> RunAiPassAsync(DiscoveryContext ctx, CancellationToken cancellationToken)
    {
        var aiAnalyzed = 0;
        if (!_aiOptions.Enabled || ctx.PendingAi.Count == 0)
        {
            return aiAnalyzed;
        }

        var remainingDaily = await GetRemainingDailyAiBudgetAsync(cancellationToken);
        var budget = Math.Min(_aiOptions.MaxJobsPerDiscoveryRun, remainingDaily);
        var selected = ctx.PendingAi
            .OrderByDescending(x => x.Deterministic.Score)
            .Take(Math.Max(0, budget))
            .ToList();

        var candidateCtx = await BuildCandidateContextAsync(ctx.Profile, cancellationToken);

        foreach (var item in selected)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                var enriched = EnrichWithMatchSemantics(candidateCtx, item.Deterministic);
                var aiResult = await AnalyzeAndPersistAsync(enriched, item.Job, item.Deterministic, item.Match, cancellationToken);
                if (aiResult.Status == AiAnalysisStatus.Succeeded)
                {
                    aiAnalyzed++;
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(ex, "AiAnalysisFailed {DiscoveryRunId} JobId={JobId}", ctx.Run.Id, item.Job.Id);
            }
        }

        // Decisions can change once AI lands, so recount this run's matches from the database.
        var matches = await _db.JobMatches
            .Where(m => m.CandidateProfileId == ctx.Profile.Id && m.CreatedAt >= ctx.Run.StartedAt)
            .ToListAsync(cancellationToken);

        ctx.Apply = matches.Count(m => m.Decision == MatchDecision.Apply);
        ctx.Review = matches.Count(m => m.Decision == MatchDecision.Review);
        ctx.Skip = matches.Count(m => m.Decision == MatchDecision.Skip);

        return aiAnalyzed;
    }

    private async Task<DiscoverJobsSummaryDto> FinalizeRunAsync(
        DiscoveryContext ctx,
        int aiAnalyzed,
        CancellationToken cancellationToken)
    {
        var run = ctx.Run;
        run.ProvidersAttempted = ctx.Sources.Count;
        run.JobsFound = ctx.TotalFound;
        run.NewJobs = ctx.TotalNew;
        run.Duplicates = ctx.TotalDuplicates;
        run.DuplicatesPreRelevance = ctx.DuplicatesPreRelevance;
        run.ApiCalls = ctx.ApiCalls;
        run.QueriesExecuted = ctx.QueriesExecuted;
        run.DotNetEvidence = ctx.DotNetEvidence;
        run.GeoEligible = ctx.GeoEligible;
        run.RelevantCount = ctx.Relevant;
        run.AiAnalyzed = aiAnalyzed;
        run.ApplyCount = ctx.Apply;
        run.ReviewCount = ctx.Review;
        run.SkipCount = ctx.Skip;
        run.CompletedAt = DateTime.UtcNow;
        run.ErrorSummary = ctx.Errors.Count == 0 ? null : Truncate(string.Join("; ", ctx.Errors), 4000);
        run.Status = ctx.Errors.Count == 0
            ? DiscoveryRunStatus.Completed
            : (ctx.TotalNew > 0 || ctx.TotalFound > 0 ? DiscoveryRunStatus.CompletedWithErrors : DiscoveryRunStatus.Failed);

        await _db.SaveChangesAsync(cancellationToken);

        foreach (var funnel in ctx.Sources.Values)
        {
            _logger.LogInformation(
                "SourceFunnel {DiscoveryRunId} Source={Source} Kind={Kind} Fetched={Fetched} UniqueNew={UniqueNew} DotNetEvidence={DotNetEvidence} GeoEligible={GeoEligible} Relevant={Relevant} AiCandidates={AiCandidates} DuplicatesInRun={DuplicatesInRun} DuplicatesInCatalog={DuplicatesInCatalog} ApiCalls={ApiCalls} Queries={Queries} DurationMs={DurationMs}",
                run.Id, funnel.Name, funnel.Kind, funnel.Fetched, funnel.UniqueNew, funnel.DotNetEvidence,
                funnel.GeoEligible, funnel.Relevant, funnel.AiCandidates, funnel.DuplicatesPreRelevance,
                funnel.DuplicatesInCatalog, funnel.ApiCalls, funnel.Queries, funnel.DurationMs);
        }

        _logger.LogInformation(
            "DiscoveryCompleted {DiscoveryRunId} Found={Found} New={New} Dupes={Dupes} DupesPreRelevance={DupesPreRelevance} DotNet={DotNet} GeoEligible={GeoEligible} Relevant={Relevant} Ai={Ai} Apply={Apply} Review={Review} Skip={Skip} ApiCalls={ApiCalls} Queries={Queries}",
            run.Id, ctx.TotalFound, ctx.TotalNew, ctx.TotalDuplicates, ctx.DuplicatesPreRelevance,
            ctx.DotNetEvidence, ctx.GeoEligible, ctx.Relevant, aiAnalyzed,
            ctx.Apply, ctx.Review, ctx.Skip, ctx.ApiCalls, ctx.QueriesExecuted);

        return new DiscoverJobsSummaryDto(
            ctx.TotalFound,
            ctx.TotalNew,
            ctx.TotalDuplicates,
            ctx.Apply,
            ctx.Review,
            ctx.Skip,
            ctx.Relevant,
            ctx.Irrelevant,
            aiAnalyzed,
            ctx.Sources.ToDictionary(kv => kv.Key, kv => kv.Value.ToDto(), StringComparer.OrdinalIgnoreCase),
            run.Id);
    }

    private static void ApplyFunnel(DiscoveryProviderRun providerRun, SourceFunnel funnel)
    {
        providerRun.Found = funnel.Fetched;
        providerRun.NewJobs = funnel.UniqueNew;
        providerRun.Duplicates = funnel.DuplicatesInCatalog;
        providerRun.DuplicatesPreRelevance = funnel.DuplicatesPreRelevance;
        providerRun.DotNetEvidence = funnel.DotNetEvidence;
        providerRun.GeoEligible = funnel.GeoEligible;
        providerRun.Relevant = funnel.Relevant;
        providerRun.AiCandidates = funnel.AiCandidates;
        providerRun.ApiCalls = funnel.ApiCalls;
        providerRun.QueriesExecuted = funnel.Queries;
        providerRun.DurationMs = funnel.DurationMs;
        providerRun.Failed = funnel.Failed;
        providerRun.ErrorMessage = Truncate(funnel.Error, 2000);
        providerRun.CompletedAt = DateTime.UtcNow;
    }

    private static string? Truncate(string? value, int maxLength) =>
        value is null || value.Length <= maxLength ? value : value[..maxLength];

    private enum IngestOutcome
    {
        DuplicateInRun,
        DuplicateInCatalog,
        Excluded,
        NewIrrelevant,
        NewRelevant
    }

    private sealed class SourceFunnel
    {
        public SourceFunnel(string name, string kind)
        {
            Name = name;
            Kind = kind;
        }

        public string Name { get; }
        public string Kind { get; }
        public int Fetched { get; set; }
        public int UniqueNew { get; set; }
        public int DuplicatesInCatalog { get; set; }
        public int DuplicatesPreRelevance { get; set; }
        public int DotNetEvidence { get; set; }
        public int GeoEligible { get; set; }
        public int Relevant { get; set; }
        public int AiCandidates { get; set; }
        public int ApiCalls { get; set; }
        public int Queries { get; set; }
        public long DurationMs { get; set; }
        public bool Failed { get; set; }
        public string? Error { get; set; }

        public ProviderDiscoveryStatsDto ToDto() =>
            new(Fetched, UniqueNew, DuplicatesInCatalog, Failed, Error, Kind, DuplicatesPreRelevance,
                DotNetEvidence, GeoEligible, Relevant, AiCandidates, ApiCalls, Queries, DurationMs);
    }

    private sealed class DiscoveryContext
    {
        public DiscoveryContext(
            DiscoveryRun run,
            CandidateProfile profile,
            IReadOnlyList<JobSearchProfile> searchProfiles,
            JobSearchCriteria criteria)
        {
            Run = run;
            Profile = profile;
            SearchProfiles = searchProfiles;
            Criteria = criteria;
        }

        public DiscoveryRun Run { get; }
        public CandidateProfile Profile { get; }
        public IReadOnlyList<JobSearchProfile> SearchProfiles { get; }
        public JobSearchCriteria Criteria { get; }

        public HashSet<string> SeenSourceKeys { get; } = new(StringComparer.OrdinalIgnoreCase);
        public HashSet<string> SeenContentHashes { get; } = new(StringComparer.OrdinalIgnoreCase);
        public List<(Job Job, JobMatch Match, JobMatchResult Deterministic)> PendingAi { get; } = [];
        public Dictionary<string, SourceFunnel> Sources { get; } = new(StringComparer.OrdinalIgnoreCase);
        public List<string> Errors { get; } = [];

        public int TotalFound { get; set; }
        public int TotalNew { get; set; }
        public int TotalDuplicates { get; set; }
        public int DuplicatesPreRelevance { get; set; }
        public int Relevant { get; set; }
        public int Irrelevant { get; set; }
        public int DotNetEvidence { get; set; }
        public int GeoEligible { get; set; }
        public int Apply { get; set; }
        public int Review { get; set; }
        public int Skip { get; set; }
        public int ApiCalls { get; set; }
        public int QueriesExecuted { get; set; }

        public SourceFunnel Funnel(string name, string kind)
        {
            if (!Sources.TryGetValue(name, out var funnel))
            {
                funnel = new SourceFunnel(name, kind);
                Sources[name] = funnel;
            }

            return funnel;
        }
    }

    public async Task<JobAiAnalysisDto> AnalyzeJobAsync(Guid jobId, CancellationToken cancellationToken = default)
    {
        var profile = await _db.CandidateProfiles
            .Include(p => p.Skills).ThenInclude(s => s.Skill)
            .OrderBy(p => p.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException("Candidate profile not found.");

        var job = await _db.Jobs.FirstOrDefaultAsync(j => j.Id == jobId, cancellationToken)
            ?? throw new NotFoundException($"Job '{jobId}' was not found.");

        var match = await _db.JobMatches
            .FirstOrDefaultAsync(m => m.JobId == jobId && m.CandidateProfileId == profile.Id, cancellationToken)
            ?? throw new NotFoundException($"Match for job '{jobId}' was not found.");

        if (match.IsManualOverride)
        {
            throw new ConflictException("Job has a manual decision override. Reset the override before re-analyzing.");
        }

        if (!_aiOptions.Enabled)
        {
            throw new ValidationAppException("AI is disabled. Enable AI:Enabled in configuration.");
        }

        var remaining = await GetRemainingDailyAiBudgetAsync(cancellationToken);
        if (remaining <= 0)
        {
            throw new ValidationAppException("Daily AI analysis limit reached.");
        }

        var deterministic = await _matchingService.EvaluateAsync(profile, job, cancellationToken);
        if (deterministic.IsBlocked)
        {
            var blockedHybrid = _hybridMatching.Combine(deterministic, null);
            _jobMatchHybrid.ApplyHybridToMatch(match, blockedHybrid, null);
            await _db.SaveChangesAsync(cancellationToken);
            throw new ValidationAppException($"Job is hard-blocked: {deterministic.BlockReason}");
        }

        var analysis = await AnalyzeAndPersistAsync(
            EnrichWithMatchSemantics(await BuildCandidateContextAsync(profile, cancellationToken), deterministic),
            job, deterministic, match, cancellationToken);
        return MapAi(analysis);
    }

    private async Task<JobAiAnalysis> AnalyzeAndPersistAsync(
        CandidateProfileContext candidate,
        Job job,
        JobMatchResult deterministic,
        JobMatch match,
        CancellationToken cancellationToken)
    {
        _logger.LogInformation("AiAnalysisStarted JobId={JobId}", job.Id);
        var sw = Stopwatch.StartNew();

        var jobCtx = new JobContext
        {
            JobId = job.Id,
            Title = job.Title,
            Company = job.Company,
            Location = job.Location,
            WorkMode = job.WorkMode,
            Description = job.Description,
            SalaryMin = job.SalaryMin,
            SalaryMax = job.SalaryMax,
            Currency = job.Currency,
            DeterministicScore = deterministic.Score,
            DeterministicDecision = deterministic.Decision,
            DeterministicMatchingSkills = deterministic.MatchingSkills,
            DeterministicMissingSkills = deterministic.MissingSkills,
            IsBlocked = deterministic.IsBlocked,
            BlockReason = deterministic.BlockReason
        };

        JobAiAnalysisResult aiResult;
        try
        {
            aiResult = await _aiAnalyzer.AnalyzeAsync(candidate, jobCtx, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            aiResult = new JobAiAnalysisResult
            {
                Status = AiAnalysisStatus.Failed,
                ErrorMessage = ex.Message,
                FitScore = 0,
                Recommendation = MatchDecision.Skip,
                Summary = "AI analysis failed.",
                Confidence = 0,
                DurationMs = sw.ElapsedMilliseconds,
                Provider = _aiOptions.Provider,
                Model = _aiOptions.Model
            };
        }

        sw.Stop();
        if (aiResult.DurationMs == 0)
        {
            aiResult = new JobAiAnalysisResult
            {
                FitScore = aiResult.FitScore,
                Recommendation = aiResult.Recommendation,
                Summary = aiResult.Summary,
                StrongMatches = aiResult.StrongMatches,
                MissingSkills = aiResult.MissingSkills,
                Blockers = aiResult.Blockers,
                Risks = aiResult.Risks,
                SeniorityFit = aiResult.SeniorityFit,
                LocationFit = aiResult.LocationFit,
                SalaryFit = aiResult.SalaryFit,
                Confidence = aiResult.Confidence,
                PromptTokens = aiResult.PromptTokens,
                CompletionTokens = aiResult.CompletionTokens,
                TotalTokens = aiResult.TotalTokens,
                EstimatedCost = aiResult.EstimatedCost,
                DurationMs = sw.ElapsedMilliseconds,
                Status = aiResult.Status,
                ErrorMessage = aiResult.ErrorMessage,
                RawResponse = aiResult.RawResponse,
                Provider = string.IsNullOrWhiteSpace(aiResult.Provider) ? _aiOptions.Provider : aiResult.Provider,
                Model = string.IsNullOrWhiteSpace(aiResult.Model) ? _aiOptions.Model : aiResult.Model
            };
        }

        var entity = new JobAiAnalysis
        {
            Id = Guid.NewGuid(),
            JobId = job.Id,
            CandidateProfileId = candidate.ProfileId,
            Provider = aiResult.Provider,
            Model = aiResult.Model,
            FitScore = aiResult.FitScore,
            Recommendation = aiResult.Recommendation,
            Summary = aiResult.Summary,
            StrongMatches = aiResult.StrongMatches.ToList(),
            MissingSkills = aiResult.MissingSkills.ToList(),
            Blockers = aiResult.Blockers.ToList(),
            Risks = aiResult.Risks.ToList(),
            SeniorityFit = aiResult.SeniorityFit,
            LocationFit = aiResult.LocationFit,
            SalaryFit = aiResult.SalaryFit,
            Confidence = aiResult.Confidence,
            PromptTokens = aiResult.PromptTokens,
            CompletionTokens = aiResult.CompletionTokens,
            TotalTokens = aiResult.TotalTokens,
            EstimatedCost = aiResult.EstimatedCost,
            DurationMs = aiResult.DurationMs,
            Status = aiResult.Status,
            ErrorMessage = aiResult.ErrorMessage,
            RawResponse = aiResult.RawResponse,
            CreatedAt = DateTime.UtcNow
        };
        _db.JobAiAnalyses.Add(entity);

        _db.AiUsageRecords.Add(new AiUsageRecord
        {
            Id = Guid.NewGuid(),
            JobId = job.Id,
            CandidateProfileId = candidate.ProfileId,
            JobAiAnalysisId = entity.Id,
            Provider = entity.Provider,
            Model = entity.Model,
            RequestedAt = entity.CreatedAt,
            PromptTokens = entity.PromptTokens,
            CompletionTokens = entity.CompletionTokens,
            TotalTokens = entity.TotalTokens,
            DurationMs = entity.DurationMs,
            Success = entity.Status == AiAnalysisStatus.Succeeded,
            EstimatedCost = entity.EstimatedCost,
            ErrorMessage = entity.ErrorMessage
        });

        if (!match.IsManualOverride)
        {
            var hybrid = _jobMatchHybrid.CombineWithStoredAi(deterministic, entity);
            _jobMatchHybrid.ApplyHybridToMatch(match, hybrid, entity.Id);
            _logger.LogInformation(
                "FinalDecisionCalculated JobId={JobId} Final={Final} Decision={Decision}",
                job.Id, hybrid.FinalScore, hybrid.Decision);

            var app = await _db.Applications
                .FirstOrDefaultAsync(a => a.JobId == job.Id && a.CandidateProfileId == candidate.ProfileId, cancellationToken);
            if (app is not null)
            {
                app.Status = MapStatus(hybrid.Decision);
                app.UpdatedAt = DateTime.UtcNow;
            }
        }

        await _db.SaveChangesAsync(cancellationToken);

        if (aiResult.Status == AiAnalysisStatus.Succeeded)
        {
            _logger.LogInformation("AiAnalysisCompleted JobId={JobId} FitScore={FitScore}", job.Id, aiResult.FitScore);
        }
        else
        {
            _logger.LogWarning("AiAnalysisFailed JobId={JobId} Error={Error}", job.Id, aiResult.ErrorMessage);
        }

        return entity;
    }

    private bool IsAiEligible(JobMatchResult deterministic, Job job)
    {
        if (!_aiOptions.Enabled)
        {
            return false;
        }

        if (deterministic.IsBlocked)
        {
            return false;
        }

        if (deterministic.Score < _aiOptions.MinimumDeterministicScore)
        {
            return false;
        }

        // Do not spend AI budget on jobs without primary-stack evidence.
        return PrimaryStackAnalyzer.HasDotNetPrimaryEvidence(job.Title, job.Description);
    }

    private async Task<int> GetRemainingDailyAiBudgetAsync(CancellationToken cancellationToken)
    {
        var start = DateTime.UtcNow.Date;
        var used = await _db.AiUsageRecords.CountAsync(r => r.RequestedAt >= start, cancellationToken);
        return Math.Max(0, _aiOptions.MaxDailyAnalyses - used);
    }

    private async Task<CandidateProfileContext> BuildCandidateContextAsync(
        CandidateProfile profile,
        CancellationToken cancellationToken)
    {
        var facts = await _db.CandidateFacts.AsNoTracking()
            .Where(f => f.CandidateProfileId == profile.Id &&
                        f.Verification != CandidateFactVerification.Rejected)
            .OrderBy(f => f.Section)
            .ThenBy(f => f.Label)
            .Select(f => f.Label + ": " + f.Value)
            .Take(40)
            .ToListAsync(cancellationToken);

        return ToCandidateContext(profile, facts);
    }

    private static CandidateProfileContext EnrichWithMatchSemantics(
        CandidateProfileContext baseContext,
        JobMatchResult deterministic) =>
        new()
        {
            ProfileId = baseContext.ProfileId,
            FullName = baseContext.FullName,
            CurrentTitle = baseContext.CurrentTitle,
            YearsOfExperience = baseContext.YearsOfExperience,
            PreferredWorkMode = baseContext.PreferredWorkMode,
            PreferredLocations = baseContext.PreferredLocations,
            MinimumSalary = baseContext.MinimumSalary,
            Currency = baseContext.Currency,
            Skills = baseContext.Skills,
            AdditionalFacts = baseContext.AdditionalFacts,
            LocationEligibilityNote = deterministic.LocationFitNote,
            DeterministicUnknownRequirements = deterministic.UnknownRequirements,
            DeterministicRisks = deterministic.Risks
        };

    private static CandidateProfileContext ToCandidateContext(
        CandidateProfile profile,
        IReadOnlyList<string>? additionalFacts = null) =>
        new()
        {
            ProfileId = profile.Id,
            FullName = profile.FullName,
            CurrentTitle = profile.CurrentTitle,
            YearsOfExperience = profile.YearsOfExperience,
            PreferredWorkMode = profile.PreferredWorkMode,
            PreferredLocations = profile.PreferredLocations,
            MinimumSalary = profile.MinimumSalary,
            Currency = profile.Currency,
            Skills = profile.Skills.Select(s => new CandidateSkillContext
            {
                Name = s.Skill.Name,
                IsCore = s.IsCore,
                YearsOfExperience = s.YearsOfExperience,
                ProficiencyLevel = s.ProficiencyLevel.ToString()
            }).ToList(),
            AdditionalFacts = additionalFacts ?? []
        };

    private static ApplicationStatus MapStatus(MatchDecision decision) =>
        decision switch
        {
            MatchDecision.Apply => ApplicationStatus.Qualified,
            MatchDecision.Review => ApplicationStatus.NeedsReview,
            _ => ApplicationStatus.Skipped
        };

    private static void CountDecision(MatchDecision decision, DiscoveryContext ctx)
    {
        switch (decision)
        {
            case MatchDecision.Apply: ctx.Apply++; break;
            case MatchDecision.Review: ctx.Review++; break;
            default: ctx.Skip++; break;
        }
    }

    private async Task UpsertOccurrenceAsync(Job canonical, Job incoming, CancellationToken cancellationToken)
    {
        var existing = await _db.JobSourceOccurrences.FirstOrDefaultAsync(
            o => o.JobId == canonical.Id && o.Source == incoming.Source && o.ExternalId == incoming.ExternalId,
            cancellationToken);

        if (existing is null)
        {
            _db.JobSourceOccurrences.Add(new JobSourceOccurrence
            {
                Id = Guid.NewGuid(),
                JobId = canonical.Id,
                Source = incoming.Source,
                ExternalId = incoming.ExternalId,
                SourceUrl = incoming.ApplicationUrl,
                FirstSeenAt = DateTime.UtcNow,
                LastSeenAt = DateTime.UtcNow,
                PostedAt = incoming.PostedAt
            });
        }
        else
        {
            existing.LastSeenAt = DateTime.UtcNow;
            existing.SourceUrl ??= incoming.ApplicationUrl;
            existing.PostedAt ??= incoming.PostedAt;
        }

        await _db.SaveChangesAsync(cancellationToken);
    }

    private async Task ApplyFreshnessAndChangeAsync(
        Job existing,
        Job incoming,
        CandidateProfile profile,
        CancellationToken cancellationToken)
    {
        var tracked = await _db.Jobs.FirstAsync(j => j.Id == existing.Id, cancellationToken);
        tracked.LastSeenAt = DateTime.UtcNow;
        tracked.LastVerifiedAt = DateTime.UtcNow;
        if (tracked.AvailabilityStatus == JobAvailabilityStatus.Unknown)
        {
            tracked.AvailabilityStatus = JobAvailabilityStatus.Open;
        }

        if (criteriaTarget(tracked, incoming))
        {
            tracked.TargetCompanyId ??= incoming.TargetCompanyId;
            tracked.SearchProfileId ??= incoming.SearchProfileId;
        }

        var contentChanged = !string.Equals(tracked.ContentHash, incoming.ContentHash, StringComparison.OrdinalIgnoreCase);
        if (contentChanged)
        {
            tracked.Title = incoming.Title;
            tracked.Company = incoming.Company;
            tracked.Location = incoming.Location;
            tracked.WorkMode = incoming.WorkMode;
            tracked.Description = incoming.Description;
            tracked.ApplicationUrl = incoming.ApplicationUrl ?? tracked.ApplicationUrl;
            tracked.NormalizedUrl = incoming.NormalizedUrl ?? tracked.NormalizedUrl;
            tracked.SalaryMin = incoming.SalaryMin ?? tracked.SalaryMin;
            tracked.SalaryMax = incoming.SalaryMax ?? tracked.SalaryMax;
            tracked.Currency = incoming.Currency ?? tracked.Currency;
            tracked.ContentHash = incoming.ContentHash;
            tracked.PostedAt = incoming.PostedAt ?? tracked.PostedAt;

            var match = await _db.JobMatches
                .FirstOrDefaultAsync(m => m.JobId == tracked.Id && m.CandidateProfileId == profile.Id, cancellationToken);
            if (match is not null && !match.IsManualOverride)
            {
                var deterministic = await _matchingService.EvaluateAsync(profile, tracked, cancellationToken);
                var analysis = await _jobMatchHybrid.ResolveStoredAnalysisAsync(
                    tracked.Id,
                    profile.Id,
                    match.LatestAiAnalysisId,
                    cancellationToken);
                var hybrid = _jobMatchHybrid.CombineWithStoredAi(deterministic, analysis);
                _jobMatchHybrid.ApplyHybridToMatch(match, hybrid, analysis?.Id);
                var app = await _db.Applications
                    .FirstOrDefaultAsync(a => a.JobId == tracked.Id && a.CandidateProfileId == profile.Id, cancellationToken);
                if (app is not null && app.Status is ApplicationStatus.Qualified or ApplicationStatus.NeedsReview or ApplicationStatus.Skipped)
                {
                    app.Status = MapStatus(hybrid.Decision);
                    app.UpdatedAt = DateTime.UtcNow;
                }
            }
        }

        await _db.SaveChangesAsync(cancellationToken);
    }

    private static bool criteriaTarget(Job tracked, Job incoming) =>
        incoming.TargetCompanyId is not null || incoming.SearchProfileId is not null;

    public static JobAiAnalysisDto MapAi(JobAiAnalysis a) =>
        new(
            a.Id,
            a.JobId,
            a.Provider,
            a.Model,
            a.FitScore,
            a.Recommendation,
            a.Summary,
            a.StrongMatches,
            a.MissingSkills,
            a.Blockers,
            a.Risks,
            a.SeniorityFit,
            a.LocationFit,
            a.SalaryFit,
            a.Confidence,
            a.PromptTokens,
            a.CompletionTokens,
            a.TotalTokens,
            a.EstimatedCost,
            a.DurationMs,
            a.Status,
            a.ErrorMessage,
            a.CreatedAt);
}

