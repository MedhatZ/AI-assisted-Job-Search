using JobAgent.Application.Phase5;

namespace JobAgent.Application.Phase6;

public sealed record MailboxMessageDto(
    string ExternalReference,
    string? Sender,
    string? Subject,
    string? Snippet,
    DateTime ReceivedAt,
    string? CompanyHint = null,
    string? JobTitleHint = null);

public sealed record MailboxConnectionDto(
    Guid Id,
    string Provider,
    string EmailAddress,
    string Status,
    DateTime? LastSuccessfulSyncAt,
    string? LastError);

public sealed record MailboxProviderDto(string Provider, bool Available, string? ConnectUrl = null);

public interface IAuthorizedMailboxConnector
{
    string Provider { get; }
    bool IsConfigured { get; }
    Task<MailboxConnectionDto?> ConnectMockAsync(string userId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<MailboxMessageDto>> FetchMessagesAsync(Guid connectionId, CancellationToken cancellationToken = default);
}

public interface IOAuthMailboxConnector : IAuthorizedMailboxConnector
{
    Task<string> StartOAuthAsync(string userId, string redirectUri, CancellationToken cancellationToken = default);
    Task<MailboxConnectionDto> CompleteOAuthAsync(string code, string state, CancellationToken cancellationToken = default);
}

public interface IMailboxService
{
    Task<IReadOnlyList<MailboxConnectionDto>> ListAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<MailboxProviderDto>> ProvidersAsync(CancellationToken cancellationToken = default);
    Task<MailboxConnectionDto> ConnectMockAsync(string userId, CancellationToken cancellationToken = default);
    Task<string> StartOAuthAsync(string provider, string userId, string redirectUri, CancellationToken cancellationToken = default);
    Task<MailboxConnectionDto> CompleteOAuthAsync(string provider, string code, string state, CancellationToken cancellationToken = default);
    Task DisconnectAsync(Guid connectionId, CancellationToken cancellationToken = default);
    Task<int> SyncAsync(Guid? connectionId = null, CancellationToken cancellationToken = default);
}

public sealed record OperationsSnapshotDto(
    bool DatabaseOk,
    bool HangfireWorkerAvailable,
    int ApplicationQueuePending,
    int RematchPending,
    int MailboxConnections,
    int FailedTasks,
    int AiUsageToday,
    IReadOnlyList<SourceHealthDto> Sources);

public sealed record SourceHealthDto(string Source, bool IsHealthy, DateTime? LastSuccessAt, DateTime? LastFailureAt, string? LastError);

public interface IOperationsService
{
    Task<OperationsSnapshotDto> GetSnapshotAsync(CancellationToken cancellationToken = default);
}
