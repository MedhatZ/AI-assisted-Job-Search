namespace JobAgent.Domain.Enums;

public enum MailboxConnectionStatus
{
    Connected = 0,
    Disconnected = 1,
    NeedsReauth = 2,
    Failed = 3
}

public enum RematchQueueStatus
{
    Pending = 0,
    Processing = 1,
    Completed = 2,
    Failed = 3
}

public enum FailedBackgroundTaskStatus
{
    Open = 0,
    Retried = 1,
    Dismissed = 2
}

public enum AuditEventType
{
    Login = 0,
    Logout = 1,
    MailboxConnect = 2,
    MailboxDisconnect = 3,
    MatchingConfigActivate = 4,
    ApplicationSubmit = 5,
    UserRoleChange = 6,
    SettingsChange = 7,
    DocumentApprove = 8,
    OutcomeConfirm = 9,
    BootstrapOwner = 10,
    DeadLetterRetry = 11
}

public enum AlertSeverity
{
    Info = 0,
    Warning = 1,
    Critical = 2
}

public enum AlertType
{
    BackgroundJobFailure = 0,
    MailboxFailure = 1,
    BackupFailure = 2,
    ProviderHealth = 3,
    Configuration = 4
}
