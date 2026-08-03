using JobAgent.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace JobAgent.Infrastructure.Persistence.Configurations;

public sealed class MailboxConnectionConfiguration : IEntityTypeConfiguration<MailboxConnection>
{
    public void Configure(EntityTypeBuilder<MailboxConnection> b)
    {
        b.HasKey(x => x.Id); b.Property(x => x.UserId).HasMaxLength(450).IsRequired();
        b.Property(x => x.Provider).HasMaxLength(32).IsRequired(); b.Property(x => x.EmailAddress).HasMaxLength(320).IsRequired();
        b.HasIndex(x => new { x.UserId, x.Provider, x.EmailAddress }).IsUnique();
    }
}
public sealed class RematchQueueItemConfiguration : IEntityTypeConfiguration<RematchQueueItem>
{
    public void Configure(EntityTypeBuilder<RematchQueueItem> b)
    {
        b.HasKey(x => x.Id); b.Property(x => x.Reason).HasMaxLength(512).IsRequired(); b.HasIndex(x => new { x.Status, x.CreatedAt });
        b.HasOne(x => x.Job).WithMany().HasForeignKey(x => x.JobId).OnDelete(DeleteBehavior.Cascade);
    }
}
public sealed class RuntimeSettingConfiguration : IEntityTypeConfiguration<RuntimeSetting>
{
    public void Configure(EntityTypeBuilder<RuntimeSetting> b) { b.HasKey(x => x.Id); b.Property(x => x.Key).HasMaxLength(200).IsRequired(); b.HasIndex(x => x.Key).IsUnique(); }
}
public sealed class SettingChangeAuditConfiguration : IEntityTypeConfiguration<SettingChangeAudit>
{ public void Configure(EntityTypeBuilder<SettingChangeAudit> b) { b.HasKey(x => x.Id); b.Property(x => x.Key).HasMaxLength(200).IsRequired(); b.HasIndex(x => x.ChangedAt); } }
public sealed class FailedBackgroundTaskConfiguration : IEntityTypeConfiguration<FailedBackgroundTask>
{ public void Configure(EntityTypeBuilder<FailedBackgroundTask> b) { b.HasKey(x => x.Id); b.Property(x => x.TaskType).HasMaxLength(200).IsRequired(); b.Property(x => x.LastError).HasMaxLength(4000).IsRequired(); } }
public sealed class AuditEventConfiguration : IEntityTypeConfiguration<AuditEvent>
{ public void Configure(EntityTypeBuilder<AuditEvent> b) { b.HasKey(x => x.Id); b.Property(x => x.Summary).HasMaxLength(1000).IsRequired(); b.HasIndex(x => x.CreatedAt); } }
public sealed class BackupMetadataConfiguration : IEntityTypeConfiguration<BackupMetadata>
{ public void Configure(EntityTypeBuilder<BackupMetadata> b) { b.HasKey(x => x.Id); b.Property(x => x.BackupType).HasMaxLength(100).IsRequired(); } }
public sealed class OAuthStateRecordConfiguration : IEntityTypeConfiguration<OAuthStateRecord>
{
    public void Configure(EntityTypeBuilder<OAuthStateRecord> b)
    {
        b.HasKey(x => x.Id); b.Property(x => x.StateHash).HasMaxLength(128).IsRequired();
        b.Property(x => x.UserId).HasMaxLength(450).IsRequired(); b.Property(x => x.Provider).HasMaxLength(32).IsRequired();
        b.Property(x => x.RedirectUri).HasMaxLength(2000).IsRequired(); b.HasIndex(x => x.StateHash).IsUnique();
    }
}
public sealed class OperationalAlertConfiguration : IEntityTypeConfiguration<OperationalAlert>
{
    public void Configure(EntityTypeBuilder<OperationalAlert> b)
    {
        b.HasKey(x => x.Id); b.Property(x => x.Component).HasMaxLength(200).IsRequired();
        b.Property(x => x.Message).HasMaxLength(4000).IsRequired(); b.Property(x => x.Fingerprint).HasMaxLength(256).IsRequired();
        b.HasIndex(x => new { x.Fingerprint, x.ResolvedAt });
    }
}
public sealed class BackupRecordConfiguration : IEntityTypeConfiguration<BackupRecord>
{
    public void Configure(EntityTypeBuilder<BackupRecord> b)
    {
        b.HasKey(x => x.Id); b.Property(x => x.Status).HasMaxLength(64).IsRequired();
        b.Property(x => x.Checksum).HasMaxLength(128); b.Property(x => x.PathOrNote).HasMaxLength(2000);
    }
}
