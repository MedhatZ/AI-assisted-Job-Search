using JobAgent.Application.Phase6;
using JobAgent.Application.Phase7;
using JobAgent.Domain.Enums;

namespace JobAgent.Infrastructure.BackgroundJobs;

public sealed class MailboxSyncJob(IMailboxService mailbox, IOperationalAlertService alerts)
{
    public async Task ExecuteAsync(CancellationToken cancellationToken = default)
    {
        try { await mailbox.SyncAsync(null, cancellationToken); }
        catch (Exception ex) { await alerts.RaiseAsync(AlertType.MailboxFailure, AlertSeverity.Warning, "MailboxSyncJob", ex.Message, "mailbox-sync-failure", cancellationToken); throw; }
    }
}

public sealed class RematchProcessorJob(IRematchQueueService rematches, IOperationalAlertService alerts)
{
    public async Task ExecuteAsync(CancellationToken cancellationToken = default)
    {
        try { await rematches.ProcessBatchAsync(cancellationToken: cancellationToken); }
        catch (Exception ex) { await alerts.RaiseAsync(AlertType.BackgroundJobFailure, AlertSeverity.Warning, "RematchProcessorJob", ex.Message, "rematch-processor-failure", cancellationToken); throw; }
    }
}

public sealed class RetentionCleanupJob(IRetentionCleanupService retention)
{
    public Task ExecuteAsync(CancellationToken cancellationToken = default) => retention.CleanupAsync(cancellationToken);
}
