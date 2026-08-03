using FluentValidation;
using JobAgent.Application.Common;
using JobAgent.Application.DTOs;
using JobAgent.Application.Interfaces;
using JobAgent.Application.Services;
using JobAgent.Domain.Enums;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace JobAgent.Api.Controllers;

[ApiController]
[Route("api/jobs")]
public sealed class JobsController : ControllerBase
{
    private readonly IJobService _jobService;
    private readonly IJobDiscoveryService _discoveryService;
    private readonly IJobRelevanceService _relevanceService;
    private readonly IJobMatchAiHybridRepairService _repairService;
    private readonly IValidator<UpdateJobDecisionRequest> _decisionValidator;
    private readonly IAppDbContext _db;

    public JobsController(
        IJobService jobService,
        IJobDiscoveryService discoveryService,
        IJobRelevanceService relevanceService,
        IJobMatchAiHybridRepairService repairService,
        IValidator<UpdateJobDecisionRequest> decisionValidator,
        IAppDbContext db)
    {
        _jobService = jobService;
        _discoveryService = discoveryService;
        _relevanceService = relevanceService;
        _repairService = repairService;
        _decisionValidator = decisionValidator;
        _db = db;
    }

    [HttpGet]
    public async Task<ActionResult<PagedResult<JobListItemDto>>> List(
        [FromQuery] string? source,
        [FromQuery] MatchDecision? decision,
        [FromQuery] int? minimumScore,
        [FromQuery] int? minimumDeterministicScore,
        [FromQuery] int? minimumAiScore,
        [FromQuery] bool? aiAnalyzed,
        [FromQuery] string? company,
        [FromQuery] WorkMode? workMode,
        [FromQuery] DateTime? discoveredFrom,
        [FromQuery] DateTime? discoveredTo,
        [FromQuery] string? search,
        [FromQuery] string? sortBy,
        [FromQuery] bool sortDesc = true,
        [FromQuery] JobRelevanceFilter relevance = JobRelevanceFilter.RelevantOnly,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await _jobService.ListAsync(new JobQuery(
            Source: source,
            Decision: decision,
            MinimumScore: minimumScore,
            MinimumDeterministicScore: minimumDeterministicScore,
            MinimumAiScore: minimumAiScore,
            AiAnalyzed: aiAnalyzed,
            Company: company,
            WorkMode: workMode,
            DiscoveredFrom: discoveredFrom,
            DiscoveredTo: discoveredTo,
            Search: search,
            SortBy: sortBy,
            SortDesc: sortDesc,
            Relevance: relevance,
            Page: page,
            PageSize: pageSize),
            cancellationToken);
        return Ok(result);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<JobDetailDto>> Get(Guid id, CancellationToken cancellationToken)
    {
        var job = await _jobService.GetByIdAsync(id, cancellationToken);
        return job is null ? NotFound() : Ok(job);
    }

    [HttpPost("relevance/reevaluate")]
    public async Task<ActionResult<JobRelevanceReevaluationSummary>> ReevaluateRelevance(CancellationToken cancellationToken)
    {
        var summary = await _relevanceService.ReevaluateAllAsync(cancellationToken);
        return Ok(summary);
    }

    [HttpPost("matches/repair-ai-hybrid")]
    public async Task<ActionResult<JobMatchAiHybridRepairSummary>> RepairAiHybridMatches(CancellationToken cancellationToken)
    {
        var summary = await _repairService.RepairStaleMatchesAsync(cancellationToken);
        return Ok(summary);
    }

    [HttpDelete("by-source/{source}")]
    public async Task<ActionResult<object>> DeleteBySource(string source, CancellationToken cancellationToken)
    {
        var deleted = await _jobService.DeleteBySourceAsync(source, cancellationToken);
        return Ok(new { source, deleted });
    }

    [HttpPost("matches/recalculate-decisions")]
    public async Task<ActionResult<object>> RecalculateDecisions(CancellationToken cancellationToken)
    {
        var updated = await _jobService.RecalculateDecisionsAsync(cancellationToken);
        return Ok(new { updated });
    }

    [HttpPost("discover")]
    public async Task<ActionResult<DiscoverJobsSummaryDto>> Discover(CancellationToken cancellationToken)
    {
        var summary = await _discoveryService.DiscoverAsync(cancellationToken);
        return Ok(summary);
    }

    [HttpPost("{id:guid}/match")]
    public async Task<ActionResult<JobMatchDto>> Rematch(Guid id, CancellationToken cancellationToken)
    {
        var match = await _jobService.RematchAsync(id, cancellationToken);
        return Ok(match);
    }

    [HttpPost("{id:guid}/analyze")]
    public async Task<ActionResult<JobAiAnalysisDto>> Analyze(Guid id, CancellationToken cancellationToken)
    {
        var analysis = await _discoveryService.AnalyzeJobAsync(id, cancellationToken);
        return Ok(analysis);
    }

    [HttpGet("{id:guid}/ai-analysis")]
    public async Task<ActionResult<JobAiAnalysisDto>> GetAiAnalysis(Guid id, CancellationToken cancellationToken)
    {
        var analysis = await _db.JobAiAnalyses.AsNoTracking()
            .Where(a => a.JobId == id)
            .OrderByDescending(a => a.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

        return analysis is null ? NotFound() : Ok(JobDiscoveryService.MapAi(analysis));
    }

    [HttpPost("{id:guid}/decision")]
    public async Task<ActionResult<JobDetailDto>> UpdateDecision(
        Guid id,
        [FromBody] UpdateJobDecisionRequest request,
        CancellationToken cancellationToken)
    {
        var validation = await _decisionValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            throw new ValidationAppException(
                "Validation failed.",
                validation.Errors.GroupBy(e => e.PropertyName)
                    .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray()));
        }

        var job = await _jobService.UpdateDecisionAsync(id, request, cancellationToken);
        return Ok(job);
    }
}
