using JobAgent.Domain.Enums;

namespace JobAgent.Domain.Entities;

public class MailboxConnection
{
    public Guid Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public string Provider { get; set; } = string.Empty;
    public string EmailAddress { get; set; } = string.Empty;
    public MailboxConnectionStatus Status { get; set; }
    public string? Scopes { get; set; }
    public string? EncryptedRefreshToken { get; set; }
    public DateTime? TokenExpiresAt { get; set; }
    public string? SyncCursor { get; set; }
    public string? LastSyncStatsJson { get; set; }
    public DateTime? LastSyncAt { get; set; }
    public DateTime? LastSuccessfulSyncAt { get; set; }
    public string? LastError { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public class RematchQueueItem
{
    public Guid Id { get; set; }
    public Guid JobId { get; set; }
    public string Reason { get; set; } = string.Empty;
    public RematchQueueStatus Status { get; set; }
    public int Attempts { get; set; }
    public string? LastError { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ProcessedAt { get; set; }

    public Job Job { get; set; } = null!;
}

public class RuntimeSetting
{
    public Guid Id { get; set; }
    public string Key { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
    public DateTime UpdatedAt { get; set; }
}

public class SettingChangeAudit
{
    public Guid Id { get; set; }
    public string? UserId { get; set; }
    public string Key { get; set; } = string.Empty;
    public string? OldValue { get; set; }
    public string? NewValue { get; set; }
    public DateTime ChangedAt { get; set; }
}

public class FailedBackgroundTask
{
    public Guid Id { get; set; }
    public string TaskType { get; set; } = string.Empty;
    public string? ReferenceId { get; set; }
    public int Attempts { get; set; }
    public string LastError { get; set; } = string.Empty;
    public FailedBackgroundTaskStatus Status { get; set; }
    public DateTime FailedAt { get; set; }
    public DateTime? ResolvedAt { get; set; }
}

public class AuditEvent
{
    public Guid Id { get; set; }
    public string? UserId { get; set; }
    public AuditEventType EventType { get; set; }
    public string Summary { get; set; } = string.Empty;
    public string? EntityType { get; set; }
    public string? EntityId { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class BackupMetadata
{
    public Guid Id { get; set; }
    public string BackupType { get; set; } = string.Empty;
    public bool Success { get; set; }
    public string? PathOrNote { get; set; }
    public string? Error { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class OAuthStateRecord
{
    public Guid Id { get; set; }
    public string StateHash { get; set; } = string.Empty;
    public string UserId { get; set; } = string.Empty;
    public string Provider { get; set; } = string.Empty;
    public string RedirectUri { get; set; } = string.Empty;
    public DateTime ExpiresAt { get; set; }
    public DateTime? UsedAt { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class OperationalAlert
{
    public Guid Id { get; set; }
    public AlertType Type { get; set; }
    public AlertSeverity Severity { get; set; }
    public string Component { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public DateTime OpenedAt { get; set; }
    public DateTime LastSeenAt { get; set; }
    public int OccurrenceCount { get; set; }
    public DateTime? AcknowledgedAt { get; set; }
    public DateTime? ResolvedAt { get; set; }
    public string Fingerprint { get; set; } = string.Empty;
}

public class BackupRecord
{
    public Guid Id { get; set; }
    public DateTime CreatedAt { get; set; }
    public long SizeBytes { get; set; }
    public string Status { get; set; } = string.Empty;
    public string? Checksum { get; set; }
    public string? PathOrNote { get; set; }
    public string? DatabaseVersion { get; set; }
    public DateTime? VerifiedAt { get; set; }
}
