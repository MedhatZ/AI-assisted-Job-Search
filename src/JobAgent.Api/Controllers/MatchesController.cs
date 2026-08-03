using JobAgent.Application.DTOs;
using JobAgent.Application.Interfaces;
using JobAgent.Application.Services;
using JobAgent.Application.Automation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authorization;
using JobAgent.Application.Security;

namespace JobAgent.Api.Controllers;

[ApiController]
[Route("api/matches")]
public sealed class MatchesController : ControllerBase
{
    private readonly IAppDbContext _db;

    public MatchesController(IAppDbContext db)
    {
        _db = db;
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<JobMatchDto>>> List(CancellationToken cancellationToken)
    {
        var matches = await _db.JobMatches
            .AsNoTracking()
            .OrderByDescending(m => m.Score)
            .ThenByDescending(m => m.CreatedAt)
            .Select(m => new JobMatchDto(
                m.Id,
                m.JobId,
                m.Score,
                m.DeterministicScore,
                m.AiFitScore,
                m.AiConfidence,
                m.Decision,
                m.Explanation,
                m.MatchingSkills,
                m.MissingSkills,
                m.IsBlocked,
                m.BlockReason,
                m.IsManualOverride,
                m.CreatedAt,
                m.UpdatedAt))
            .ToListAsync(cancellationToken);

        return Ok(matches);
    }
}

[ApiController]
[Route("api/applications")]
public sealed class ApplicationsController : ControllerBase
{
    private readonly IApplicationService _applicationService;
    private readonly IJobApplicationService _jobApplications;

    public ApplicationsController(IApplicationService applicationService, IJobApplicationService jobApplications)
    {
        _applicationService = applicationService;
        _jobApplications = jobApplications;
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ApplicationDto>>> List(CancellationToken cancellationToken)
    {
        return Ok(await _applicationService.ListAsync(cancellationToken));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApplicationDetailDto>> Get(Guid id, CancellationToken cancellationToken)
        => Ok(await _jobApplications.GetAsync(id, cancellationToken));

    [HttpPost("{jobId:guid}/prepare")]
    public async Task<ActionResult<ApplicationDetailDto>> Prepare(Guid jobId, CancellationToken cancellationToken)
    {
        var result = await _jobApplications.PrepareAsync(jobId, cancellationToken);
        return Ok(result);
    }

    [HttpPost("{id:guid}/run")]
    public async Task<ActionResult<ApplicationAutomationResultDto>> Run(
        Guid id,
        [FromQuery] bool? dryRun,
        CancellationToken cancellationToken)
        => Ok(await _jobApplications.RunAsync(id, dryRun, cancellationToken));

    [HttpPost("{id:guid}/resume")]
    public async Task<ActionResult<ApplicationAutomationResultDto>> Resume(Guid id, CancellationToken cancellationToken)
        => Ok(await _jobApplications.ResumeAsync(id, cancellationToken));

    [HttpPost("{id:guid}/submit")]
    [Authorize(Policy = AppPermissions.SubmitApplications)]
    public async Task<ActionResult<ApplicationAutomationResultDto>> Submit(Guid id, CancellationToken cancellationToken)
        => Ok(await _jobApplications.SubmitAsync(id, cancellationToken));

    [HttpPost("{id:guid}/skip")]
    public async Task<ActionResult<ApplicationDetailDto>> Skip(Guid id, CancellationToken cancellationToken)
        => Ok(await _jobApplications.SkipAsync(id, cancellationToken));

    [HttpGet("{id:guid}/runs")]
    public async Task<ActionResult<IReadOnlyList<ApplicationAutomationRunDto>>> Runs(Guid id, CancellationToken cancellationToken)
        => Ok(await _jobApplications.ListRunsAsync(id, cancellationToken));

    [HttpGet("{id:guid}/review-items")]
    public async Task<ActionResult<IReadOnlyList<ApplicationReviewItemDto>>> ReviewItems(Guid id, CancellationToken cancellationToken)
        => Ok(await _jobApplications.ListReviewItemsAsync(id, cancellationToken));

    [HttpGet("{id:guid}/artifacts/{*storageKey}")]
    public async Task<IActionResult> Artifact(Guid id, string storageKey, CancellationToken cancellationToken)
    {
        var stream = await _jobApplications.OpenArtifactAsync(id, storageKey, cancellationToken);
        return File(stream, "image/png");
    }

    [HttpPut("{id:guid}/status")]
    public async Task<ActionResult<ApplicationDto>> UpdateStatus(
        Guid id,
        [FromBody] UpdateApplicationStatusRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _applicationService.UpdateStatusAsync(id, request, cancellationToken);
        return Ok(result);
    }
}

[ApiController]
[Route("api/review")]
public sealed class ReviewQueueController : ControllerBase
{
    private readonly IReviewQueueService _reviews;

    public ReviewQueueController(IReviewQueueService reviews) => _reviews = reviews;

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ApplicationReviewItemDto>>> List(CancellationToken cancellationToken)
        => Ok(await _reviews.ListPendingAsync(cancellationToken));

    [HttpPost("{id:guid}/resolve")]
    public async Task<ActionResult<ApplicationReviewItemDto>> Resolve(
        Guid id,
        [FromBody] ResolveReviewItemRequest request,
        CancellationToken cancellationToken)
        => Ok(await _reviews.ResolveAsync(id, request, cancellationToken));

    [HttpPost("{id:guid}/skip")]
    public async Task<ActionResult<ApplicationReviewItemDto>> Skip(Guid id, CancellationToken cancellationToken)
        => Ok(await _reviews.SkipAsync(id, cancellationToken));
}

[ApiController]
[Route("api/application-providers")]
public sealed class ApplicationProvidersController : ControllerBase
{
    private readonly IApplicationProviderResolver _resolver;

    public ApplicationProvidersController(IApplicationProviderResolver resolver) => _resolver = resolver;

    [HttpGet]
    public ActionResult<IReadOnlyList<ApplicationProviderInfo>> List() => Ok(_resolver.ListProviders());
}

[ApiController]
[Route("api/dashboard")]
public sealed class DashboardController : ControllerBase
{
    private readonly IDashboardService _dashboardService;

    public DashboardController(IDashboardService dashboardService)
    {
        _dashboardService = dashboardService;
    }

    [HttpGet]
    public async Task<ActionResult<DashboardMetricsDto>> Get(CancellationToken cancellationToken)
    {
        return Ok(await _dashboardService.GetMetricsAsync(cancellationToken));
    }
}

[ApiController]
[Route("api/answers")]
public sealed class AnswersController : ControllerBase
{
    private readonly IAnswerBankService _answers;

    public AnswersController(IAnswerBankService answers) => _answers = answers;

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ApplicationAnswerDto>>> List(
        [FromQuery] string? search,
        [FromQuery] Domain.Enums.AnswerCategory? category,
        CancellationToken cancellationToken)
        => Ok(await _answers.ListAsync(search, category, cancellationToken));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApplicationAnswerDto>> Get(Guid id, CancellationToken cancellationToken)
    {
        var answer = await _answers.GetAsync(id, cancellationToken);
        return answer is null ? NotFound() : Ok(answer);
    }

    [HttpPost]
    public async Task<ActionResult<ApplicationAnswerDto>> Create(
        [FromBody] UpsertApplicationAnswerRequest request,
        CancellationToken cancellationToken)
    {
        var created = await _answers.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ApplicationAnswerDto>> Update(
        Guid id,
        [FromBody] UpsertApplicationAnswerRequest request,
        CancellationToken cancellationToken)
        => Ok(await _answers.UpdateAsync(id, request, cancellationToken));

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await _answers.DeleteAsync(id, cancellationToken);
        return NoContent();
    }

    [HttpPost("match")]
    public async Task<ActionResult<MatchAnswerResponse>> Match(
        [FromBody] MatchAnswerRequest request,
        CancellationToken cancellationToken)
        => Ok(await _answers.MatchAsync(request, cancellationToken));
}

[ApiController]
[Route("api/discovery/runs")]
public sealed class DiscoveryRunsController : ControllerBase
{
    private readonly IDiscoveryHistoryService _history;

    public DiscoveryRunsController(IDiscoveryHistoryService history) => _history = history;

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<DiscoveryRunDto>>> List(
        [FromQuery] int take = 20,
        CancellationToken cancellationToken = default)
        => Ok(await _history.ListAsync(take, cancellationToken));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<DiscoveryRunDto>> Get(Guid id, CancellationToken cancellationToken)
    {
        var run = await _history.GetAsync(id, cancellationToken);
        return run is null ? NotFound() : Ok(run);
    }
}

[ApiController]
[Route("api/ai")]
public sealed class AiController : ControllerBase
{
    private readonly IAiUsageService _usage;
    private readonly ISettingsService _settings;

    public AiController(IAiUsageService usage, ISettingsService settings)
    {
        _usage = usage;
        _settings = settings;
    }

    [HttpGet("usage")]
    public async Task<ActionResult<AiUsageSummaryDto>> Usage(CancellationToken cancellationToken)
        => Ok(await _usage.GetSummaryAsync(cancellationToken));
}

[ApiController]
[Route("api/settings")]
public sealed class SettingsController : ControllerBase
{
    private readonly ISettingsService _settings;

    public SettingsController(ISettingsService settings) => _settings = settings;

    [HttpGet]
    public async Task<ActionResult<RuntimeSettingsDto>> Get(CancellationToken cancellationToken)
        => Ok(await _settings.GetAsync(cancellationToken));
}
