using JobAgent.Application.Interfaces;
using JobAgent.Application.Options;
using JobAgent.Application.Phase7;
using JobAgent.Domain.Entities;
using JobAgent.Domain.Enums;
using JobAgent.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Configuration;

namespace JobAgent.Infrastructure.Phase7;

public sealed class OperationalAlertService(IAppDbContext db) : IOperationalAlertService
{
    public async Task<OperationalAlertDto> RaiseAsync(AlertType type, AlertSeverity severity, string component, string message, string fingerprint, CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        var alert = await db.OperationalAlerts.SingleOrDefaultAsync(x => x.Fingerprint == fingerprint && x.ResolvedAt == null, ct);
        if (alert is null)
        {
            alert = new OperationalAlert { Id = Guid.NewGuid(), Type = type, Severity = severity, Component = component, Message = message, Fingerprint = fingerprint, OpenedAt = now, LastSeenAt = now, OccurrenceCount = 1 };
            db.OperationalAlerts.Add(alert);
        }
        else { alert.Severity = severity; alert.Message = message; alert.LastSeenAt = now; alert.OccurrenceCount++; }
        await db.SaveChangesAsync(ct); return Map(alert);
    }
    public async Task AcknowledgeAsync(Guid id, CancellationToken ct = default)
    {
        var alert = await db.OperationalAlerts.SingleOrDefaultAsync(x => x.Id == id, ct) ?? throw new InvalidOperationException("Alert was not found.");
        alert.AcknowledgedAt = DateTime.UtcNow; await db.SaveChangesAsync(ct);
    }
    public async Task ResolveAsync(Guid id, CancellationToken ct = default)
    {
        var alert = await db.OperationalAlerts.SingleOrDefaultAsync(x => x.Id == id, ct) ?? throw new InvalidOperationException("Alert was not found.");
        alert.ResolvedAt = DateTime.UtcNow; await db.SaveChangesAsync(ct);
    }
    public async Task<IReadOnlyList<OperationalAlertDto>> ListActiveAsync(CancellationToken ct = default) =>
        await db.OperationalAlerts.AsNoTracking().Where(x => x.ResolvedAt == null).OrderByDescending(x => x.Severity).ThenByDescending(x => x.LastSeenAt).Select(x => new OperationalAlertDto(x.Id, x.Type, x.Severity, x.Component, x.Message, x.OpenedAt, x.LastSeenAt, x.OccurrenceCount, x.AcknowledgedAt, x.ResolvedAt, x.Fingerprint)).ToListAsync(ct);
    private static OperationalAlertDto Map(OperationalAlert x) => new(x.Id, x.Type, x.Severity, x.Component, x.Message, x.OpenedAt, x.LastSeenAt, x.OccurrenceCount, x.AcknowledgedAt, x.ResolvedAt, x.Fingerprint);
}

public sealed class ReleaseReadinessService(
    AppDbContext db,
    IHostEnvironment environment,
    IOptions<SecurityOptions> security,
    IOptions<ApplicationAutomationOptions> automation,
    IOptions<ProductionTestOptions> productionTest,
    IOptions<MailboxOptions> mailbox,
    IOptions<AiOptions> ai,
    IOptions<FileStorageOptions> storage,
    IConfiguration configuration) : IReleaseReadinessService
{
    public async Task<ReleaseReadinessDto> EvaluateAsync(CancellationToken ct = default)
    {
        var checks = new List<ReleaseReadinessCheckDto>();
        try { await db.Database.CanConnectAsync(ct); checks.Add(new("Database", "Ready", "Database is reachable.")); }
        catch { checks.Add(new("Database", "Blocked", "Database is unreachable.")); }
        var pending = await db.Database.GetPendingMigrationsAsync(ct);
        checks.Add(new("Migrations", pending.Any() ? "Blocked" : "Ready", pending.Any() ? $"Pending migrations: {string.Join(", ", pending)}" : "No pending migrations."));
        var uploadPath = storage.Value.RootPath;
        try { Directory.CreateDirectory(uploadPath); var probe = Path.Combine(uploadPath, $".write-probe-{Guid.NewGuid():N}"); await File.WriteAllTextAsync(probe, "ok", ct); File.Delete(probe); checks.Add(new("Storage", "Ready", "Upload storage is writable.")); }
        catch { checks.Add(new("Storage", "Blocked", "Upload storage is not writable.")); }
        var keyPath = configuration["DataProtection:KeysPath"] ?? "dp-keys";
        checks.Add(new("Data protection", Directory.Exists(keyPath) ? "Ready" : "Blocked", Directory.Exists(keyPath) ? $"Keys path exists: {keyPath}" : $"Keys path missing: {keyPath}"));
        var jwtRequired = !environment.IsDevelopment();
        checks.Add(new("JWT", !jwtRequired || !string.IsNullOrWhiteSpace(security.Value.JwtSigningKey) ? "Ready" : "Blocked", !jwtRequired || !string.IsNullOrWhiteSpace(security.Value.JwtSigningKey) ? "JWT signing key configured." : "JWT signing key is required outside Development."));
        checks.Add(new("Mailbox", !mailbox.Value.Enabled || (!string.IsNullOrWhiteSpace(mailbox.Value.GoogleClientId) || !string.IsNullOrWhiteSpace(mailbox.Value.MicrosoftClientId)) ? "Ready" : "Warning", mailbox.Value.Enabled ? "Mailbox enabled; configure at least one OAuth provider." : "Mailbox is disabled."));
        checks.Add(new("AI", !ai.Value.Enabled || !string.IsNullOrWhiteSpace(ai.Value.ApiKey) ? "Ready" : "Warning", ai.Value.Enabled ? "AI requires a configured API key." : "AI is disabled."));
        var critical = await db.OperationalAlerts.AnyAsync(x => x.ResolvedAt == null && x.Severity == AlertSeverity.Critical, ct);
        checks.Add(new("Critical alerts", critical ? "Blocked" : "Ready", critical ? "Unresolved critical operational alerts exist." : "No critical alerts."));
        checks.Add(new("External submission", automation.Value.ExternalSubmissionEnabled ? "Warning" : "Ready", automation.Value.ExternalSubmissionEnabled ? "External submissions are enabled." : "External submissions remain disabled."));
        checks.Add(new("Production test mode", productionTest.Value.Enabled ? "Warning" : "Ready", productionTest.Value.Enabled ? "Soak mode blocks all external submissions." : "Soak mode is disabled."));
        var status = checks.Any(x => x.Status == "Blocked") ? "Blocked" : checks.Any(x => x.Status == "Warning") ? "Warning" : "Ready";
        return new(status, checks);
    }
}
