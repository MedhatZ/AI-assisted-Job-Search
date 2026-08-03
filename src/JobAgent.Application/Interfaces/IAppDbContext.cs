using JobAgent.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using ApplicationEntity = JobAgent.Domain.Entities.Application;

namespace JobAgent.Application.Interfaces;

public interface IAppDbContext
{
    DbSet<CandidateProfile> CandidateProfiles { get; }
    DbSet<Skill> Skills { get; }
    DbSet<CandidateSkill> CandidateSkills { get; }
    DbSet<CV> CVs { get; }
    DbSet<Job> Jobs { get; }
    DbSet<JobMatch> JobMatches { get; }
    DbSet<ApplicationEntity> Applications { get; }
    DbSet<JobAiAnalysis> JobAiAnalyses { get; }
    DbSet<ApplicationAnswer> ApplicationAnswers { get; }
    DbSet<DiscoveryRun> DiscoveryRuns { get; }
    DbSet<DiscoveryProviderRun> DiscoveryProviderRuns { get; }
    DbSet<DiscoveryQueryRun> DiscoveryQueryRuns { get; }
    DbSet<AiUsageRecord> AiUsageRecords { get; }
    DbSet<ApplicationReviewItem> ApplicationReviewItems { get; }
    DbSet<ApplicationAutomationRun> ApplicationAutomationRuns { get; }
    DbSet<ApplicationAutomationStep> ApplicationAutomationSteps { get; }
    DbSet<CvVersion> CvVersions { get; }
    DbSet<CandidateFact> CandidateFacts { get; }
    DbSet<CoverLetterVersion> CoverLetterVersions { get; }
    DbSet<ApplicationQueueItem> ApplicationQueueItems { get; }
    DbSet<ApplicationEvent> ApplicationEvents { get; }
    DbSet<JobSearchProfile> JobSearchProfiles { get; }
    DbSet<TargetCompany> TargetCompanies { get; }
    DbSet<JobSourceOccurrence> JobSourceOccurrences { get; }
    DbSet<DailyJobAgentRun> DailyJobAgentRuns { get; }
    DbSet<DailyActionItem> DailyActionItems { get; }
    DbSet<MatchingOptimizationSuggestion> MatchingOptimizationSuggestions { get; }
    DbSet<MatchingConfigurationVersion> MatchingConfigurationVersions { get; }
    DbSet<ApplicationResponse> ApplicationResponses { get; }
    DbSet<AppNotification> AppNotifications { get; }
    DbSet<ApplicationSnapshot> ApplicationSnapshots { get; }
    DbSet<JobSourceHealthRecord> JobSourceHealthRecords { get; }
    DbSet<AiResultCacheEntry> AiResultCacheEntries { get; }
    DbSet<MailboxConnection> MailboxConnections { get; }
    DbSet<RematchQueueItem> RematchQueueItems { get; }
    DbSet<RuntimeSetting> RuntimeSettings { get; }
    DbSet<SettingChangeAudit> SettingChangeAudits { get; }
    DbSet<FailedBackgroundTask> FailedBackgroundTasks { get; }
    DbSet<AuditEvent> AuditEvents { get; }
    DbSet<BackupMetadata> BackupMetadata { get; }
    DbSet<OAuthStateRecord> OAuthStateRecords { get; }
    DbSet<OperationalAlert> OperationalAlerts { get; }
    DbSet<BackupRecord> BackupRecords { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
