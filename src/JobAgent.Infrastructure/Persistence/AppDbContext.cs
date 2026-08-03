using JobAgent.Application.Interfaces;
using JobAgent.Domain.Entities;
using JobAgent.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using ApplicationEntity = JobAgent.Domain.Entities.Application;

namespace JobAgent.Infrastructure.Persistence;

public sealed class AppDbContext : IdentityDbContext<ApplicationUser>, IAppDbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    public DbSet<CandidateProfile> CandidateProfiles => Set<CandidateProfile>();
    public DbSet<Skill> Skills => Set<Skill>();
    public DbSet<CandidateSkill> CandidateSkills => Set<CandidateSkill>();
    public DbSet<CV> CVs => Set<CV>();
    public DbSet<Job> Jobs => Set<Job>();
    public DbSet<JobMatch> JobMatches => Set<JobMatch>();
    public DbSet<ApplicationEntity> Applications => Set<ApplicationEntity>();
    public DbSet<JobAiAnalysis> JobAiAnalyses => Set<JobAiAnalysis>();
    public DbSet<ApplicationAnswer> ApplicationAnswers => Set<ApplicationAnswer>();
    public DbSet<DiscoveryRun> DiscoveryRuns => Set<DiscoveryRun>();
    public DbSet<DiscoveryProviderRun> DiscoveryProviderRuns => Set<DiscoveryProviderRun>();
    public DbSet<DiscoveryQueryRun> DiscoveryQueryRuns => Set<DiscoveryQueryRun>();
    public DbSet<AiUsageRecord> AiUsageRecords => Set<AiUsageRecord>();
    public DbSet<ApplicationReviewItem> ApplicationReviewItems => Set<ApplicationReviewItem>();
    public DbSet<ApplicationAutomationRun> ApplicationAutomationRuns => Set<ApplicationAutomationRun>();
    public DbSet<ApplicationAutomationStep> ApplicationAutomationSteps => Set<ApplicationAutomationStep>();
    public DbSet<CvVersion> CvVersions => Set<CvVersion>();
    public DbSet<CandidateFact> CandidateFacts => Set<CandidateFact>();
    public DbSet<CoverLetterVersion> CoverLetterVersions => Set<CoverLetterVersion>();
    public DbSet<ApplicationQueueItem> ApplicationQueueItems => Set<ApplicationQueueItem>();
    public DbSet<ApplicationEvent> ApplicationEvents => Set<ApplicationEvent>();
    public DbSet<JobSearchProfile> JobSearchProfiles => Set<JobSearchProfile>();
    public DbSet<TargetCompany> TargetCompanies => Set<TargetCompany>();
    public DbSet<JobSourceOccurrence> JobSourceOccurrences => Set<JobSourceOccurrence>();
    public DbSet<DailyJobAgentRun> DailyJobAgentRuns => Set<DailyJobAgentRun>();
    public DbSet<DailyActionItem> DailyActionItems => Set<DailyActionItem>();
    public DbSet<MatchingOptimizationSuggestion> MatchingOptimizationSuggestions => Set<MatchingOptimizationSuggestion>();
    public DbSet<MatchingConfigurationVersion> MatchingConfigurationVersions => Set<MatchingConfigurationVersion>();
    public DbSet<ApplicationResponse> ApplicationResponses => Set<ApplicationResponse>();
    public DbSet<AppNotification> AppNotifications => Set<AppNotification>();
    public DbSet<ApplicationSnapshot> ApplicationSnapshots => Set<ApplicationSnapshot>();
    public DbSet<JobSourceHealthRecord> JobSourceHealthRecords => Set<JobSourceHealthRecord>();
    public DbSet<AiResultCacheEntry> AiResultCacheEntries => Set<AiResultCacheEntry>();
    public DbSet<MailboxConnection> MailboxConnections => Set<MailboxConnection>();
    public DbSet<RematchQueueItem> RematchQueueItems => Set<RematchQueueItem>();
    public DbSet<RuntimeSetting> RuntimeSettings => Set<RuntimeSetting>();
    public DbSet<SettingChangeAudit> SettingChangeAudits => Set<SettingChangeAudit>();
    public DbSet<FailedBackgroundTask> FailedBackgroundTasks => Set<FailedBackgroundTask>();
    public DbSet<AuditEvent> AuditEvents => Set<AuditEvent>();
    public DbSet<BackupMetadata> BackupMetadata => Set<BackupMetadata>();
    public DbSet<OAuthStateRecord> OAuthStateRecords => Set<OAuthStateRecord>();
    public DbSet<OperationalAlert> OperationalAlerts => Set<OperationalAlert>();
    public DbSet<BackupRecord> BackupRecords => Set<BackupRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }
}
