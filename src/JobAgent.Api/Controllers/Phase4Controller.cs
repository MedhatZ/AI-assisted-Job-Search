using JobAgent.Application.Analytics;
using JobAgent.Application.Documents;
using JobAgent.Application.Queue;
using JobAgent.Domain.Enums;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using JobAgent.Application.Security;

namespace JobAgent.Api.Controllers;

[ApiController]
[Route("api/analytics")]
public sealed class AnalyticsController : ControllerBase
{
    private readonly IAnalyticsService _analytics;

    public AnalyticsController(IAnalyticsService analytics) => _analytics = analytics;

    [HttpGet("funnel")]
    public async Task<ActionResult<FunnelAnalyticsDto>> Funnel(CancellationToken cancellationToken)
        => Ok(await _analytics.GetFunnelAsync(cancellationToken));

    [HttpGet("roles")]
    public async Task<ActionResult<IReadOnlyList<RateBucketDto>>> Roles(CancellationToken cancellationToken)
        => Ok(await _analytics.GetRolesAsync(cancellationToken));

    [HttpGet("sources")]
    public async Task<ActionResult<IReadOnlyList<RateBucketDto>>> Sources(CancellationToken cancellationToken)
        => Ok(await _analytics.GetSourcesAsync(cancellationToken));

    [HttpGet("cvs")]
    public async Task<ActionResult<IReadOnlyList<RateBucketDto>>> Cvs(CancellationToken cancellationToken)
        => Ok(await _analytics.GetCvsAsync(cancellationToken));

    [HttpGet("scores")]
    public async Task<ActionResult<IReadOnlyList<RateBucketDto>>> Scores(CancellationToken cancellationToken)
        => Ok(await _analytics.GetScoresAsync(cancellationToken));

    [HttpGet("skills")]
    public async Task<ActionResult<IReadOnlyList<RateBucketDto>>> Skills(CancellationToken cancellationToken)
        => Ok(await _analytics.GetSkillsAsync(cancellationToken));

    [HttpGet("strategy")]
    public async Task<ActionResult<IReadOnlyList<StrategyRecommendationDto>>> Strategy(CancellationToken cancellationToken)
        => Ok(await _analytics.GetStrategyAsync(cancellationToken));
}

[ApiController]
[Route("api")]
public sealed class DocumentsController : ControllerBase
{
    private readonly ICvParsingService _parsing;
    private readonly ICvTailoringService _tailoring;
    private readonly ICvVersionService _cvVersions;
    private readonly ICoverLetterGenerationService _coverGen;
    private readonly ICoverLetterService _covers;
    private readonly ICandidateFactService _facts;

    public DocumentsController(
        ICvParsingService parsing,
        ICvTailoringService tailoring,
        ICvVersionService cvVersions,
        ICoverLetterGenerationService coverGen,
        ICoverLetterService covers,
        ICandidateFactService facts)
    {
        _parsing = parsing;
        _tailoring = tailoring;
        _cvVersions = cvVersions;
        _coverGen = coverGen;
        _covers = covers;
        _facts = facts;
    }

    [HttpPost("cvs/{id:guid}/parse")]
    public async Task<ActionResult<IReadOnlyList<CandidateFactDto>>> ParseCv(Guid id, CancellationToken cancellationToken)
        => Ok(await _parsing.ParseMasterCvAsync(id, cancellationToken));

    [HttpGet("candidate-facts")]
    public async Task<ActionResult<IReadOnlyList<CandidateFactDto>>> Facts(CancellationToken cancellationToken)
        => Ok(await _facts.ListAsync(cancellationToken));

    [HttpPost("candidate-facts/{id:guid}/verification")]
    public async Task<ActionResult<CandidateFactDto>> VerifyFact(
        Guid id,
        [FromBody] UpdateFactVerificationRequest request,
        CancellationToken cancellationToken)
        => Ok(await _facts.UpdateVerificationAsync(id, request.Verification, cancellationToken));

    [HttpPost("jobs/{id:guid}/cv/tailor")]
    public async Task<ActionResult<CvVersionDto>> Tailor(Guid id, CancellationToken cancellationToken)
        => Ok(await _tailoring.TailorAsync(id, cancellationToken));

    [HttpGet("jobs/{id:guid}/cv/versions")]
    public async Task<ActionResult<IReadOnlyList<CvVersionDto>>> CvVersions(Guid id, CancellationToken cancellationToken)
        => Ok(await _cvVersions.ListForJobAsync(id, cancellationToken));

    [HttpGet("cv-versions")]
    public async Task<ActionResult<IReadOnlyList<CvVersionDto>>> AllCvVersions(CancellationToken cancellationToken)
        => Ok(await _cvVersions.ListAllAsync(cancellationToken));

    [HttpPost("cv-versions/{id:guid}/approve")]
    public async Task<ActionResult<CvVersionDto>> ApproveCv(Guid id, CancellationToken cancellationToken)
        => Ok(await _cvVersions.ApproveAsync(id, cancellationToken));

    [HttpPost("cv-versions/{id:guid}/reject")]
    public async Task<ActionResult<CvVersionDto>> RejectCv(Guid id, CancellationToken cancellationToken)
        => Ok(await _cvVersions.RejectAsync(id, cancellationToken));

    [HttpGet("cv-versions/{id:guid}/download")]
    public async Task<IActionResult> DownloadCv(Guid id, CancellationToken cancellationToken)
    {
        var stream = await _cvVersions.OpenAsync(id, cancellationToken);
        return File(stream, "application/vnd.openxmlformats-officedocument.wordprocessingml.document", $"cv-{id:N}.docx");
    }

    [HttpPost("jobs/{id:guid}/cover-letter/generate")]
    public async Task<ActionResult<CoverLetterVersionDto>> GenerateCover(Guid id, CancellationToken cancellationToken)
        => Ok(await _coverGen.GenerateAsync(id, cancellationToken));

    [HttpGet("jobs/{id:guid}/cover-letters")]
    public async Task<ActionResult<IReadOnlyList<CoverLetterVersionDto>>> CoverLetters(Guid id, CancellationToken cancellationToken)
        => Ok(await _covers.ListForJobAsync(id, cancellationToken));

    [HttpPut("cover-letters/{id:guid}")]
    public async Task<ActionResult<CoverLetterVersionDto>> UpdateCover(
        Guid id,
        [FromBody] UpdateCoverLetterRequest request,
        CancellationToken cancellationToken)
        => Ok(await _covers.UpdateAsync(id, request.Content, cancellationToken));

    [HttpPost("cover-letters/{id:guid}/approve")]
    public async Task<ActionResult<CoverLetterVersionDto>> ApproveCover(Guid id, CancellationToken cancellationToken)
        => Ok(await _covers.ApproveAsync(id, cancellationToken));

    [HttpPost("cover-letters/{id:guid}/reject")]
    public async Task<ActionResult<CoverLetterVersionDto>> RejectCover(Guid id, CancellationToken cancellationToken)
        => Ok(await _covers.RejectAsync(id, cancellationToken));
}

public sealed record UpdateFactVerificationRequest(CandidateFactVerification Verification);
public sealed record UpdateCoverLetterRequest(string Content);

[ApiController]
[Route("api/application-queue")]
public sealed class ApplicationQueueController : ControllerBase
{
    private readonly IApplicationQueueService _queue;

    public ApplicationQueueController(IApplicationQueueService queue) => _queue = queue;

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ApplicationQueueItemDto>>> List(CancellationToken cancellationToken)
        => Ok(await _queue.ListAsync(cancellationToken));

    [HttpPost("{id:guid}/retry")]
    public async Task<ActionResult<ApplicationQueueItemDto>> Retry(Guid id, CancellationToken cancellationToken)
        => Ok(await _queue.RetryAsync(id, cancellationToken));

    [HttpPut("{id:guid}/priority")]
    public async Task<ActionResult<ApplicationQueueItemDto>> Priority(
        Guid id,
        [FromBody] UpdateQueuePriorityRequest request,
        CancellationToken cancellationToken)
        => Ok(await _queue.UpdatePriorityAsync(id, request.Priority, cancellationToken));
}

public sealed record UpdateQueuePriorityRequest(int Priority);

[ApiController]
[Route("api/applications")]
public sealed class ApplicationPhase4Controller : ControllerBase
{
    private readonly IApplicationQueueService _queue;
    private readonly IApplicationOutcomeService _outcomes;

    public ApplicationPhase4Controller(IApplicationQueueService queue, IApplicationOutcomeService outcomes)
    {
        _queue = queue;
        _outcomes = outcomes;
    }

    [HttpPost("{id:guid}/queue")]
    [Authorize(Policy = AppPermissions.SubmitApplications)]
    public async Task<ActionResult<ApplicationQueueItemDto>> Enqueue(
        Guid id,
        [FromBody] EnqueueApplicationRequest? request,
        CancellationToken cancellationToken)
        => Ok(await _queue.EnqueueAsync(id, request?.Priority, cancellationToken));

    [HttpDelete("{id:guid}/queue")]
    public async Task<IActionResult> Dequeue(Guid id, CancellationToken cancellationToken)
    {
        await _queue.RemoveAsync(id, cancellationToken);
        return NoContent();
    }

    [HttpGet("{id:guid}/events")]
    public async Task<ActionResult<IReadOnlyList<ApplicationEventDto>>> Events(Guid id, CancellationToken cancellationToken)
        => Ok(await _outcomes.ListEventsAsync(id, cancellationToken));

    [HttpPost("{id:guid}/events")]
    public async Task<ActionResult<ApplicationEventDto>> AddEvent(
        Guid id,
        [FromBody] AddApplicationEventRequest request,
        CancellationToken cancellationToken)
        => Ok(await _outcomes.AddEventAsync(id, request, cancellationToken));

    [HttpGet("{id:guid}/interview-probability")]
    public async Task<ActionResult<InterviewProbabilityDto>> Probability(Guid id, CancellationToken cancellationToken)
        => Ok(await _outcomes.EstimateInterviewProbabilityAsync(id, cancellationToken));
}

public sealed record EnqueueApplicationRequest(int? Priority);
