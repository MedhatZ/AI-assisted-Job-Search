using JobAgent.Application.Phase6;
using JobAgent.Application.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace JobAgent.Api.Controllers;

[ApiController, Route("api/runtime-settings"), Authorize(Policy = AppPermissions.ManageSettings)]
public sealed class RuntimeSettingsController(IRuntimeSettingsService settings) : ControllerBase
{
    public sealed record SetSettingRequest(string Value);
    [HttpGet] public Task<IReadOnlyList<RuntimeSettingDto>> Get(CancellationToken ct) => settings.GetAsync(ct);
    [HttpPut("{key}")] public async Task<IActionResult> Set(string key, SetSettingRequest request, CancellationToken ct)
    {
        await settings.SetAsync(key, request.Value, User.FindFirstValue(ClaimTypes.NameIdentifier), ct); return NoContent();
    }
}
