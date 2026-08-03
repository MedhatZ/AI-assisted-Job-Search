using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using JobAgent.Application.Interfaces;
using JobAgent.Application.Options;
using JobAgent.Application.Security;
using JobAgent.Domain.Entities;
using JobAgent.Domain.Enums;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace JobAgent.Infrastructure.Identity;

public sealed class JwtTokenService(IOptions<SecurityOptions> options) : IJwtTokenService
{
    public string CreateToken(CurrentUser user)
    {
        var security = options.Value;
        if (string.IsNullOrWhiteSpace(security.JwtSigningKey))
            throw new InvalidOperationException("Security:JwtSigningKey is required to issue tokens.");
        var claims = new List<Claim> { new(ClaimTypes.NameIdentifier, user.Id), new(ClaimTypes.Email, user.Email) };
        claims.AddRange(user.Roles.Select(role => new Claim(ClaimTypes.Role, role)));
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(security.JwtSigningKey));
        return new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(
            issuer: security.JwtIssuer, audience: security.JwtAudience, claims: claims,
            expires: DateTime.UtcNow.AddHours(8), signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256)));
    }
}

public sealed class SecretProtector(IDataProtectionProvider provider) : ISecretProtector
{
    private readonly IDataProtector _protector = provider.CreateProtector("JobAgent.Phase6.Secrets.v1");
    public string Protect(string value) => _protector.Protect(value);
    public string Unprotect(string protectedValue) => _protector.Unprotect(protectedValue);
}

public sealed class AuditService(IAppDbContext db) : IAuditService
{
    public async Task RecordAsync(AuditEventType eventType, string summary, string? entityType = null, string? entityId = null,
        string? userId = null, CancellationToken cancellationToken = default)
    {
        db.AuditEvents.Add(new AuditEvent { Id = Guid.NewGuid(), UserId = userId, EventType = eventType, Summary = summary, EntityType = entityType, EntityId = entityId, CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync(cancellationToken);
    }
}

public sealed class AuthService(
    UserManager<ApplicationUser> users,
    SignInManager<ApplicationUser> signIn,
    IJwtTokenService tokens,
    IOptions<BootstrapOptions> bootstrap,
    IAuditService audit,
    IHttpContextAccessor http) : IAuthService
{
    public async Task<LoginResult> LoginAsync(string email, string password, CancellationToken cancellationToken = default)
    {
        var user = await users.FindByEmailAsync(email.Trim());
        if (user is null || user.IsDisabled) return new(false, null, "Invalid email or password.", null);
        var result = await signIn.CheckPasswordSignInAsync(user, password, lockoutOnFailure: true);
        if (!result.Succeeded) return new(false, null, result.IsLockedOut ? "Account is locked." : "Invalid email or password.", null);
        var current = new CurrentUser(user.Id, user.Email!, (await users.GetRolesAsync(user)).ToList());
        await audit.RecordAsync(AuditEventType.Login, "User logged in.", "User", user.Id, user.Id, cancellationToken);
        return new(true, tokens.CreateToken(current), null, current);
    }
    public Task LogoutAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    public async Task<CurrentUser?> GetCurrentUserAsync(CancellationToken cancellationToken = default)
    {
        var id = http.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (id is null) return null;
        var user = await users.FindByIdAsync(id);
        return user is null ? null : new CurrentUser(user.Id, user.Email ?? "", (await users.GetRolesAsync(user)).ToList());
    }
    public async Task<bool> HasOwnerAsync(CancellationToken cancellationToken = default) =>
        (await users.GetUsersInRoleAsync(AppRoles.Owner)).Count > 0;
    public async Task<bool> BootstrapOwnerIfNeededAsync(CancellationToken cancellationToken = default)
    {
        if (await HasOwnerAsync(cancellationToken)) return false;
        var options = bootstrap.Value;
        if (string.IsNullOrWhiteSpace(options.AdminEmail) || string.IsNullOrWhiteSpace(options.AdminPassword)) return false;
        var user = new ApplicationUser { UserName = options.AdminEmail.Trim(), Email = options.AdminEmail.Trim(), EmailConfirmed = true, CreatedAt = DateTime.UtcNow };
        var result = await users.CreateAsync(user, options.AdminPassword);
        if (!result.Succeeded) throw new InvalidOperationException($"Bootstrap owner failed: {string.Join("; ", result.Errors.Select(e => e.Description))}");
        await users.AddToRoleAsync(user, AppRoles.Owner);
        await audit.RecordAsync(AuditEventType.BootstrapOwner, "Bootstrap owner created.", "User", user.Id, user.Id, cancellationToken);
        return true;
    }
}

public sealed class UserAdminService(UserManager<ApplicationUser> users, IAuditService audit) : IUserAdminService
{
    public async Task<IReadOnlyList<UserAdminDto>> ListAsync(CancellationToken cancellationToken = default)
    {
        var result = new List<UserAdminDto>();
        foreach (var user in users.Users.OrderBy(x => x.Email).ToList())
            result.Add(new(user.Id, user.Email ?? "", user.IsDisabled, user.CreatedAt, (await users.GetRolesAsync(user)).ToList()));
        return result;
    }
    public async Task SetRoleAsync(string userId, string role, CancellationToken cancellationToken = default)
    {
        if (!AppRoles.All.Contains(role)) throw new ArgumentOutOfRangeException(nameof(role));
        var user = await users.FindByIdAsync(userId) ?? throw new KeyNotFoundException("User was not found.");
        var existing = await users.GetRolesAsync(user);
        if (existing.Count > 0) await users.RemoveFromRolesAsync(user, existing);
        await users.AddToRoleAsync(user, role);
        await audit.RecordAsync(AuditEventType.UserRoleChange, $"Role changed to {role}.", "User", userId, cancellationToken: cancellationToken);
    }
    public async Task SetEnabledAsync(string userId, bool enabled, CancellationToken cancellationToken = default)
    {
        var user = await users.FindByIdAsync(userId) ?? throw new KeyNotFoundException("User was not found.");
        user.IsDisabled = !enabled;
        await users.UpdateAsync(user);
    }
}
