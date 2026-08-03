using JobAgent.Domain.Enums;

namespace JobAgent.Application.Security;

public sealed record LoginResult(bool Succeeded, string? Token, string? Error, CurrentUser? User);
public sealed record CurrentUser(string Id, string Email, IReadOnlyList<string> Roles);
public sealed record UserAdminDto(string Id, string Email, bool IsDisabled, DateTime CreatedAt, IReadOnlyList<string> Roles);

public interface IAuthService
{
    Task<LoginResult> LoginAsync(string email, string password, CancellationToken cancellationToken = default);
    Task LogoutAsync(CancellationToken cancellationToken = default);
    Task<CurrentUser?> GetCurrentUserAsync(CancellationToken cancellationToken = default);
    Task<bool> BootstrapOwnerIfNeededAsync(CancellationToken cancellationToken = default);
    Task<bool> HasOwnerAsync(CancellationToken cancellationToken = default);
}

public interface IUserAdminService
{
    Task<IReadOnlyList<UserAdminDto>> ListAsync(CancellationToken cancellationToken = default);
    Task SetRoleAsync(string userId, string role, CancellationToken cancellationToken = default);
    Task SetEnabledAsync(string userId, bool enabled, CancellationToken cancellationToken = default);
}

public interface IJwtTokenService { string CreateToken(CurrentUser user); }
public interface ISecretProtector { string Protect(string value); string Unprotect(string protectedValue); }
public interface IAuditService
{
    Task RecordAsync(AuditEventType eventType, string summary, string? entityType = null, string? entityId = null,
        string? userId = null, CancellationToken cancellationToken = default);
}
