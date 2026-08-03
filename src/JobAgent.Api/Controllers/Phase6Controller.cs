using System.Security.Claims;
using JobAgent.Application.Phase6;
using JobAgent.Application.Security;
using JobAgent.Application.Phase7;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace JobAgent.Api.Controllers;

[ApiController, Route("api/mailbox"), Authorize(Policy = AppPermissions.ManageMailbox), EnableRateLimiting("mailbox")]
public sealed class MailboxController(IMailboxService mailbox) : ControllerBase
{
    [HttpGet] public Task<IReadOnlyList<MailboxConnectionDto>> List(CancellationToken ct) => mailbox.ListAsync(ct);
    [HttpGet("providers")] public Task<IReadOnlyList<MailboxProviderDto>> Providers(CancellationToken ct) => mailbox.ProvidersAsync(ct);
    [HttpPost("mock/connect")]
    public Task<MailboxConnectionDto> ConnectMock(CancellationToken ct) =>
        mailbox.ConnectMockAsync(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "local-user", ct);
    [HttpDelete("{id:guid}")] public async Task<IActionResult> Disconnect(Guid id, CancellationToken ct) { await mailbox.DisconnectAsync(id, ct); return NoContent(); }
    [HttpPost("sync")] public Task<int> Sync([FromQuery] Guid? connectionId, CancellationToken ct) => mailbox.SyncAsync(connectionId, ct);
    [HttpGet("connect/{provider}")]
    public async Task<IActionResult> Connect(string provider, CancellationToken ct)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? throw new UnauthorizedAccessException();
        var redirectUri = Url.ActionLink(nameof(Callback), values: new { provider }) ?? throw new InvalidOperationException("Unable to create OAuth callback URL.");
        return Redirect(await mailbox.StartOAuthAsync(provider, userId, redirectUri, ct));
    }
    [AllowAnonymous, HttpGet("{provider}/callback")]
    public async Task<IActionResult> Callback(string provider, [FromQuery] string code, [FromQuery] string state, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(state)) return BadRequest("Missing OAuth code or state.");
        await mailbox.CompleteOAuthAsync(provider, code, state, ct);
        return Redirect("/");
    }
}

[ApiController, Route("api/operations"), Authorize(Policy = AppPermissions.ViewOperations)]
public sealed class OperationsController(IOperationsService operations, IFailedBackgroundTaskService failed, IOperationalAlertService alerts, IReleaseReadinessService readiness) : ControllerBase
{
    [HttpGet] public Task<OperationsSnapshotDto> Snapshot(CancellationToken ct) => operations.GetSnapshotAsync(ct);
    [HttpGet("failed-tasks")] public Task<IReadOnlyList<FailedBackgroundTaskDto>> FailedTasks(CancellationToken ct) => failed.ListAsync(ct);
    [HttpPost("failed-tasks/{id:guid}/retry")] public async Task<IActionResult> Retry(Guid id, CancellationToken ct) { await failed.RetryAsync(id, ct); return NoContent(); }
    [HttpPost("failed-tasks/{id:guid}/dismiss")] public async Task<IActionResult> Dismiss(Guid id, CancellationToken ct) { await failed.DismissAsync(id, ct); return NoContent(); }
    [HttpGet("alerts")] public Task<IReadOnlyList<OperationalAlertDto>> Alerts(CancellationToken ct) => alerts.ListActiveAsync(ct);
    [HttpPost("alerts/{id:guid}/acknowledge")] public async Task<IActionResult> Acknowledge(Guid id, CancellationToken ct) { await alerts.AcknowledgeAsync(id, ct); return NoContent(); }
    [HttpPost("alerts/{id:guid}/resolve")] public async Task<IActionResult> Resolve(Guid id, CancellationToken ct) { await alerts.ResolveAsync(id, ct); return NoContent(); }
    [AllowAnonymous, HttpGet("release-readiness")] public Task<ReleaseReadinessDto> ReleaseReadiness(CancellationToken ct) => readiness.EvaluateAsync(ct);
}
