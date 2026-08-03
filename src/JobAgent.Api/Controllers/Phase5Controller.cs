using JobAgent.Application.Interfaces;
using JobAgent.Application.Phase5;
using Microsoft.AspNetCore.Mvc;

namespace JobAgent.Api.Controllers;

[ApiController]
[Route("api/search-profiles")]
public sealed class SearchProfilesController : ControllerBase
{
    private readonly IJobSearchProfileService _service;
    public SearchProfilesController(IJobSearchProfileService service) => _service = service;

    [HttpGet] public async Task<ActionResult<IReadOnlyList<JobSearchProfileDto>>> List(CancellationToken ct) => Ok(await _service.ListAsync(ct));
    [HttpPost] public async Task<ActionResult<JobSearchProfileDto>> Create(UpsertJobSearchProfileRequest request, CancellationToken ct) => Ok(await _service.CreateAsync(request, ct));
    [HttpPut("{id:guid}")] public async Task<ActionResult<JobSearchProfileDto>> Update(Guid id, UpsertJobSearchProfileRequest request, CancellationToken ct) => Ok(await _service.UpdateAsync(id, request, ct));
    [HttpDelete("{id:guid}")] public async Task<IActionResult> Delete(Guid id, CancellationToken ct) { await _service.DeleteAsync(id, ct); return NoContent(); }
    [HttpPost("{id:guid}/run")] public async Task<ActionResult<DiscoverJobsSummaryDtoLite>> Run(Guid id, CancellationToken ct) => Ok(await _service.RunAsync(id, ct));
    [HttpPost("{id:guid}/duplicate")] public async Task<ActionResult<JobSearchProfileDto>> Duplicate(Guid id, CancellationToken ct) => Ok(await _service.DuplicateAsync(id, ct));
}

[ApiController]
[Route("api/target-companies")]
public sealed class TargetCompaniesController : ControllerBase
{
    private readonly ITargetCompanyService _service;
    public TargetCompaniesController(ITargetCompanyService service) => _service = service;

    [HttpGet] public async Task<ActionResult<IReadOnlyList<TargetCompanyDto>>> List(CancellationToken ct) => Ok(await _service.ListAsync(ct));
    [HttpPost] public async Task<ActionResult<TargetCompanyDto>> Create(UpsertTargetCompanyRequest request, CancellationToken ct) => Ok(await _service.CreateAsync(request, ct));
    [HttpPut("{id:guid}")] public async Task<ActionResult<TargetCompanyDto>> Update(Guid id, UpsertTargetCompanyRequest request, CancellationToken ct) => Ok(await _service.UpdateAsync(id, request, ct));
    [HttpDelete("{id:guid}")] public async Task<IActionResult> Delete(Guid id, CancellationToken ct) { await _service.DeleteAsync(id, ct); return NoContent(); }
}

[ApiController]
[Route("api/agent")]
public sealed class DailyAgentController : ControllerBase
{
    private readonly IDailyJobAgentService _agent;
    public DailyAgentController(IDailyJobAgentService agent) => _agent = agent;

    [HttpPost("run")] public async Task<ActionResult<DailyAgentRunDto>> Run(CancellationToken ct) => Ok(await _agent.RunAsync(ct));
    [HttpGet("runs")] public async Task<ActionResult<IReadOnlyList<DailyAgentRunDto>>> Runs(CancellationToken ct) => Ok(await _agent.ListRunsAsync(ct));
    [HttpGet("today")] public async Task<ActionResult<TodayDashboardDto>> Today(CancellationToken ct) => Ok(await _agent.GetTodayAsync(ct));
}

[ApiController]
[Route("api/actions")]
public sealed class DailyActionsController : ControllerBase
{
    private readonly IDailyActionService _service;
    public DailyActionsController(IDailyActionService service) => _service = service;

    [HttpGet] public async Task<ActionResult<IReadOnlyList<DailyActionItemDto>>> List([FromQuery] DateOnly? date, CancellationToken ct) => Ok(await _service.ListAsync(date, ct));
    [HttpPost("{id:guid}/complete")] public async Task<ActionResult<DailyActionItemDto>> Complete(Guid id, CancellationToken ct) => Ok(await _service.CompleteAsync(id, ct));
    [HttpPost("{id:guid}/dismiss")] public async Task<ActionResult<DailyActionItemDto>> Dismiss(Guid id, CancellationToken ct) => Ok(await _service.DismissAsync(id, ct));
}

[ApiController]
[Route("api/matching")]
public sealed class MatchingController : ControllerBase
{
    private readonly IMatchingOptimizationService _optimization;
    public MatchingController(IMatchingOptimizationService optimization) => _optimization = optimization;

    [HttpGet("optimization")] public async Task<ActionResult<IReadOnlyList<MatchingOptimizationSuggestionDto>>> List(CancellationToken ct) => Ok(await _optimization.ListAsync(ct));
    [HttpPost("optimization/{id:guid}/approve")] public async Task<ActionResult<MatchingConfigurationVersionDto>> Approve(Guid id, CancellationToken ct) => Ok(await _optimization.ApproveAsync(id, ct));
    [HttpPost("optimization/{id:guid}/reject")] public async Task<IActionResult> Reject(Guid id, CancellationToken ct) { await _optimization.RejectAsync(id, ct); return NoContent(); }
    [HttpPost("optimization/{id:guid}/backtest")] public async Task<ActionResult<MatchingBacktestDto>> Backtest(Guid id, CancellationToken ct) => Ok(await _optimization.BacktestAsync(id, ct));
    [HttpGet("configurations")] public async Task<ActionResult<IReadOnlyList<MatchingConfigurationVersionDto>>> Configurations(CancellationToken ct) => Ok(await _optimization.ListConfigurationsAsync(ct));
    [HttpPost("configurations/{id:guid}/activate")] public async Task<IActionResult> Activate(Guid id, CancellationToken ct) { await _optimization.ActivateAsync(id, ct); return NoContent(); }
}

[ApiController]
[Route("api/responses")]
public sealed class ResponsesController : ControllerBase
{
    private readonly IApplicationResponseService _service;
    public ResponsesController(IApplicationResponseService service) => _service = service;

    [HttpGet] public async Task<ActionResult<IReadOnlyList<ApplicationResponseDto>>> List(CancellationToken ct) => Ok(await _service.ListAsync(ct));
    [HttpPost("import")] public async Task<ActionResult<ApplicationResponseDto>> Import(ApplicationResponseMessage request, CancellationToken ct) => Ok(await _service.ImportAsync(request, ct));
    [HttpPost("{id:guid}/confirm")] public async Task<ActionResult<ApplicationResponseDto>> Confirm(Guid id, CancellationToken ct) => Ok(await _service.ConfirmAsync(id, ct));
    [HttpPost("{id:guid}/ignore")] public async Task<IActionResult> Ignore(Guid id, CancellationToken ct) { await _service.IgnoreAsync(id, ct); return NoContent(); }
    [HttpPost("{id:guid}/match")] public async Task<IActionResult> Match(Guid id, MatchResponseRequest request, CancellationToken ct) { await _service.MatchManuallyAsync(id, request.ApplicationId, ct); return NoContent(); }
}

public sealed record MatchResponseRequest(Guid ApplicationId);

[ApiController]
[Route("api/notifications")]
public sealed class NotificationsController : ControllerBase
{
    private readonly INotificationService _service;
    public NotificationsController(INotificationService service) => _service = service;

    [HttpGet] public async Task<ActionResult<IReadOnlyList<AppNotificationDto>>> List(CancellationToken ct) => Ok(await _service.ListAsync(ct));
    [HttpPost("{id:guid}/read")] public async Task<IActionResult> MarkRead(Guid id, CancellationToken ct) { await _service.MarkReadAsync(id, ct); return NoContent(); }
}

[ApiController]
[Route("api/source-health")]
public sealed class SourceHealthController : ControllerBase
{
    private readonly IJobSourceHealthService _service;
    public SourceHealthController(IJobSourceHealthService service) => _service = service;

    [HttpGet] public async Task<IActionResult> List(CancellationToken ct) => Ok(await _service.ListAsync(ct));
}
