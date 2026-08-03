using JobAgent.Domain.Enums;

namespace JobAgent.Application.Phase7;

public sealed record OperationalAlertDto(Guid Id, AlertType Type, AlertSeverity Severity, string Component, string Message,
    DateTime OpenedAt, DateTime LastSeenAt, int OccurrenceCount, DateTime? AcknowledgedAt, DateTime? ResolvedAt, string Fingerprint);

public interface IOperationalAlertService
{
    Task<OperationalAlertDto> RaiseAsync(AlertType type, AlertSeverity severity, string component, string message, string fingerprint, CancellationToken cancellationToken = default);
    Task AcknowledgeAsync(Guid id, CancellationToken cancellationToken = default);
    Task ResolveAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<OperationalAlertDto>> ListActiveAsync(CancellationToken cancellationToken = default);
}

public sealed record ReleaseReadinessCheckDto(string Name, string Status, string Message);
public sealed record ReleaseReadinessDto(string Status, IReadOnlyList<ReleaseReadinessCheckDto> Checks);

public interface IReleaseReadinessService
{
    Task<ReleaseReadinessDto> EvaluateAsync(CancellationToken cancellationToken = default);
}
