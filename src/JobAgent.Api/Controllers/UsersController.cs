using JobAgent.Application.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace JobAgent.Api.Controllers;

[ApiController, Route("api/users"), Authorize(Policy = AppPermissions.ManageUsers)]
public sealed class UsersController(IUserAdminService users) : ControllerBase
{
    public sealed record RoleRequest(string Role);
    public sealed record EnabledRequest(bool Enabled);

    [HttpGet] public async Task<IReadOnlyList<UserAdminDto>> List(CancellationToken ct) => await users.ListAsync(ct);
    [HttpPut("{id}/role")] public async Task<IActionResult> SetRole(string id, RoleRequest request, CancellationToken ct)
    { await users.SetRoleAsync(id, request.Role, ct); return NoContent(); }
    [HttpPut("{id}/enabled")] public async Task<IActionResult> SetEnabled(string id, EnabledRequest request, CancellationToken ct)
    { await users.SetEnabledAsync(id, request.Enabled, ct); return NoContent(); }
}
