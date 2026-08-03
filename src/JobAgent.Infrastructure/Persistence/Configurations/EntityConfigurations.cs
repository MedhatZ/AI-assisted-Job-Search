using JobAgent.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ApplicationEntity = JobAgent.Domain.Entities.Application;

namespace JobAgent.Infrastructure.Persistence.Configurations;

public sealed class CandidateProfileConfiguration : IEntityTypeConfiguration<CandidateProfile>
{
    public void Configure(EntityTypeBuilder<CandidateProfile> builder)
    {
        builder.ToTable("CandidateProfiles");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.FullName).HasMaxLength(200).IsRequired();
        builder.Property(x => x.CurrentTitle).HasMaxLength(200).IsRequired();
        builder.Property(x => x.YearsOfExperience).HasPrecision(5, 2);
        builder.Property(x => x.MinimumSalary).HasPrecision(18, 2);
        builder.Property(x => x.Currency).HasMaxLength(10);
        builder.Property(x => x.PreferredLocations)
            .HasColumnType("text[]");
    }
}

public sealed class SkillConfiguration : IEntityTypeConfiguration<Skill>
{
    public void Configure(EntityTypeBuilder<Skill> builder)
    {
        builder.ToTable("Skills");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Name).HasMaxLength(100).IsRequired();
        builder.Property(x => x.NormalizedName).HasMaxLength(100).IsRequired();
        builder.HasIndex(x => x.NormalizedName).IsUnique();
        builder.HasIndex(x => x.Name);
    }
}

public sealed class CandidateSkillConfiguration : IEntityTypeConfiguration<CandidateSkill>
{
    public void Configure(EntityTypeBuilder<CandidateSkill> builder)
    {
        builder.ToTable("CandidateSkills");
        builder.HasKey(x => new { x.CandidateProfileId, x.SkillId });
        builder.Property(x => x.YearsOfExperience).HasPrecision(5, 2);
        builder.HasOne(x => x.CandidateProfile)
            .WithMany(x => x.Skills)
            .HasForeignKey(x => x.CandidateProfileId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.Skill)
            .WithMany(x => x.CandidateSkills)
            .HasForeignKey(x => x.SkillId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => x.IsCore);
    }
}

public sealed class CvConfiguration : IEntityTypeConfiguration<CV>
{
    public void Configure(EntityTypeBuilder<CV> builder)
    {
        builder.ToTable("CVs");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.FileName).HasMaxLength(260).IsRequired();
        builder.Property(x => x.StorageKey).HasMaxLength(500).IsRequired();
        builder.Property(x => x.ContentType).HasMaxLength(150).IsRequired();
        builder.HasOne(x => x.CandidateProfile)
            .WithMany(x => x.CVs)
            .HasForeignKey(x => x.CandidateProfileId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(x => new { x.CandidateProfileId, x.IsPrimary });
    }
}

public sealed class JobConfiguration : IEntityTypeConfiguration<Job>
{
    public void Configure(EntityTypeBuilder<Job> builder)
    {
        builder.ToTable("Jobs");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.ExternalId).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Source).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Title).HasMaxLength(300).IsRequired();
        builder.Property(x => x.Company).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Location).HasMaxLength(200);
        builder.Property(x => x.ApplicationUrl).HasMaxLength(1000);
        builder.Property(x => x.NormalizedUrl).HasMaxLength(1000);
        builder.Property(x => x.ContentHash).HasMaxLength(64).IsRequired();
        builder.Property(x => x.Currency).HasMaxLength(10);
        builder.Property(x => x.SalaryMin).HasPrecision(18, 2);
        builder.Property(x => x.SalaryMax).HasPrecision(18, 2);
        builder.Property(x => x.Description).IsRequired();
        builder.Property(x => x.PriorityReasonJson).HasMaxLength(4000);
        builder.Property(x => x.AvailabilityStatus).HasConversion<string>().HasMaxLength(30);

        builder.HasIndex(x => new { x.Source, x.ExternalId }).IsUnique();
        builder.HasIndex(x => x.ExternalId);
        builder.HasIndex(x => x.Source);
        builder.HasIndex(x => x.Company);
        builder.HasIndex(x => x.PostedAt);
        builder.HasIndex(x => x.DiscoveredAt);
        builder.HasIndex(x => x.NormalizedUrl);
        builder.HasIndex(x => x.ContentHash);
        builder.HasIndex(x => new { x.Title, x.Company });
        builder.HasIndex(x => x.SearchProfileId);
        builder.HasIndex(x => x.TargetCompanyId);
        builder.HasIndex(x => x.PriorityScore);
    }
}

public sealed class JobMatchConfiguration : IEntityTypeConfiguration<JobMatch>
{
    public void Configure(EntityTypeBuilder<JobMatch> builder)
    {
        builder.ToTable("JobMatches");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Explanation).IsRequired();
        builder.Property(x => x.MatchingSkills).HasColumnType("text[]");
        builder.Property(x => x.MissingSkills).HasColumnType("text[]");
        builder.Property(x => x.BlockReason).HasMaxLength(500);
        builder.Property(x => x.RelevanceReason).HasMaxLength(1000);
        builder.HasIndex(x => x.Relevance);

        builder.HasOne(x => x.Job)
            .WithMany(x => x.Matches)
            .HasForeignKey(x => x.JobId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.CandidateProfile)
            .WithMany(x => x.Matches)
            .HasForeignKey(x => x.CandidateProfileId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => new { x.JobId, x.CandidateProfileId }).IsUnique();
        builder.HasIndex(x => x.Score);
        builder.HasIndex(x => x.DeterministicScore);
        builder.HasIndex(x => x.AiFitScore);
        builder.HasIndex(x => x.Decision);
        builder.HasIndex(x => x.IsManualOverride);
    }
}

public sealed class ApplicationConfiguration : IEntityTypeConfiguration<ApplicationEntity>
{
    public void Configure(EntityTypeBuilder<ApplicationEntity> builder)
    {
        builder.ToTable("Applications");
        builder.HasKey(x => x.Id);
        builder.HasOne(x => x.Job)
            .WithMany(x => x.Applications)
            .HasForeignKey(x => x.JobId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.CandidateProfile)
            .WithMany(x => x.Applications)
            .HasForeignKey(x => x.CandidateProfileId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(x => new { x.JobId, x.CandidateProfileId }).IsUnique();
        builder.HasIndex(x => x.Status);
        builder.Property(x => x.Provider).HasMaxLength(100);
        builder.Property(x => x.ExternalConfirmationReference).HasMaxLength(500);
        builder.Property(x => x.FailureCode).HasMaxLength(100);
        builder.Property(x => x.FailureMessage).HasMaxLength(2000);
        builder.Property(x => x.LastScreenshotStorageKey).HasMaxLength(500);
        builder.Property(x => x.RoleCategory).HasMaxLength(100);
        builder.HasOne(x => x.SelectedCv)
            .WithMany()
            .HasForeignKey(x => x.SelectedCvId)
            .OnDelete(DeleteBehavior.SetNull);
        builder.HasOne(x => x.SelectedCvVersion)
            .WithMany()
            .HasForeignKey(x => x.SelectedCvVersionId)
            .OnDelete(DeleteBehavior.SetNull);
        builder.HasOne(x => x.SelectedCoverLetter)
            .WithMany()
            .HasForeignKey(x => x.SelectedCoverLetterId)
            .OnDelete(DeleteBehavior.SetNull);
        builder.HasIndex(x => x.Outcome);
        builder.HasIndex(x => x.RoleCategory);
        builder.HasIndex(x => x.MatchingConfigurationVersionId);
        builder.HasIndex(x => x.ApplicationSnapshotId);
    }
}

public sealed class ApplicationReviewItemConfiguration : IEntityTypeConfiguration<ApplicationReviewItem>
{
    public void Configure(EntityTypeBuilder<ApplicationReviewItem> builder)
    {
        builder.ToTable("ApplicationReviewItems");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.QuestionText).HasMaxLength(1000).IsRequired();
        builder.Property(x => x.NormalizedQuestion).HasMaxLength(1000).IsRequired();
        builder.Property(x => x.FieldType).HasMaxLength(100);
        builder.Property(x => x.SuggestedAnswer).HasMaxLength(4000);
        builder.Property(x => x.ResolvedAnswer).HasMaxLength(4000);
        builder.Property(x => x.ScreenshotStorageKey).HasMaxLength(500);
        builder.HasOne(x => x.Application)
            .WithMany(x => x.ReviewItems)
            .HasForeignKey(x => x.ApplicationId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.Job)
            .WithMany()
            .HasForeignKey(x => x.JobId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(x => x.Status);
        builder.HasIndex(x => x.ApplicationId);
        builder.HasIndex(x => x.CreatedAt);
    }
}

public sealed class ApplicationAutomationRunConfiguration : IEntityTypeConfiguration<ApplicationAutomationRun>
{
    public void Configure(EntityTypeBuilder<ApplicationAutomationRun> builder)
    {
        builder.ToTable("ApplicationAutomationRuns");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Provider).HasMaxLength(100).IsRequired();
        builder.Property(x => x.FailureCode).HasMaxLength(100);
        builder.Property(x => x.FailureMessage).HasMaxLength(2000);
        builder.Property(x => x.FinalUrl).HasMaxLength(1000);
        builder.Property(x => x.ScreenshotStorageKey).HasMaxLength(500);
        builder.HasOne(x => x.Application)
            .WithMany(x => x.AutomationRuns)
            .HasForeignKey(x => x.ApplicationId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(x => x.ApplicationId);
        builder.HasIndex(x => x.Status);
        builder.HasIndex(x => x.StartedAt);
    }
}

public sealed class ApplicationAutomationStepConfiguration : IEntityTypeConfiguration<ApplicationAutomationStep>
{
    public void Configure(EntityTypeBuilder<ApplicationAutomationStep> builder)
    {
        builder.ToTable("ApplicationAutomationSteps");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Action).HasMaxLength(100).IsRequired();
        builder.Property(x => x.FieldName).HasMaxLength(300);
        builder.Property(x => x.Message).HasMaxLength(2000);
        builder.HasOne(x => x.Run)
            .WithMany(x => x.Steps)
            .HasForeignKey(x => x.RunId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(x => x.RunId);
    }
}

public sealed class JobAiAnalysisConfiguration : IEntityTypeConfiguration<JobAiAnalysis>
{
    public void Configure(EntityTypeBuilder<JobAiAnalysis> builder)
    {
        builder.ToTable("JobAiAnalyses");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Provider).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Model).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Summary).IsRequired();
        builder.Property(x => x.SeniorityFit).HasMaxLength(50);
        builder.Property(x => x.LocationFit).HasMaxLength(50);
        builder.Property(x => x.SalaryFit).HasMaxLength(50);
        builder.Property(x => x.ErrorMessage).HasMaxLength(2000);
        builder.Property(x => x.EstimatedCost).HasPrecision(18, 6);
        builder.Property(x => x.StrongMatches).HasColumnType("text[]");
        builder.Property(x => x.MissingSkills).HasColumnType("text[]");
        builder.Property(x => x.Blockers).HasColumnType("text[]");
        builder.Property(x => x.Risks).HasColumnType("text[]");

        builder.HasOne(x => x.Job)
            .WithMany()
            .HasForeignKey(x => x.JobId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.CandidateProfile)
            .WithMany()
            .HasForeignKey(x => x.CandidateProfileId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => new { x.JobId, x.CandidateProfileId, x.CreatedAt });
        builder.HasIndex(x => x.Status);
        builder.HasIndex(x => x.CreatedAt);
    }
}

public sealed class ApplicationAnswerConfiguration : IEntityTypeConfiguration<ApplicationAnswer>
{
    public void Configure(EntityTypeBuilder<ApplicationAnswer> builder)
    {
        builder.ToTable("ApplicationAnswers");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Question).HasMaxLength(1000).IsRequired();
        builder.Property(x => x.NormalizedQuestion).HasMaxLength(1000).IsRequired();
        builder.Property(x => x.Answer).IsRequired();
        builder.HasIndex(x => x.NormalizedQuestion);
        builder.HasIndex(x => x.Category);
        builder.HasIndex(x => x.IsVerified);
    }
}

public sealed class DiscoveryRunConfiguration : IEntityTypeConfiguration<DiscoveryRun>
{
    public void Configure(EntityTypeBuilder<DiscoveryRun> builder)
    {
        builder.ToTable("DiscoveryRuns");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.ErrorSummary).HasMaxLength(4000);
        builder.HasIndex(x => x.StartedAt);
        builder.HasIndex(x => x.Status);
        builder.HasIndex(x => x.TriggeredBy);
    }
}

public sealed class DiscoveryProviderRunConfiguration : IEntityTypeConfiguration<DiscoveryProviderRun>
{
    public void Configure(EntityTypeBuilder<DiscoveryProviderRun> builder)
    {
        builder.ToTable("DiscoveryProviderRuns");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.ProviderName).HasMaxLength(100).IsRequired();
        builder.Property(x => x.SourceKind).HasMaxLength(20).IsRequired();
        builder.Property(x => x.ErrorMessage).HasMaxLength(2000);
        builder.HasOne(x => x.DiscoveryRun)
            .WithMany(x => x.ProviderRuns)
            .HasForeignKey(x => x.DiscoveryRunId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(x => x.ProviderName);
    }
}

public sealed class DiscoveryQueryRunConfiguration : IEntityTypeConfiguration<DiscoveryQueryRun>
{
    public void Configure(EntityTypeBuilder<DiscoveryQueryRun> builder)
    {
        builder.ToTable("DiscoveryQueryRuns");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.ProviderName).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Family).HasMaxLength(120).IsRequired();
        builder.Property(x => x.Term).HasMaxLength(300).IsRequired();
        builder.Property(x => x.GeoLabel).HasMaxLength(120).IsRequired();
        builder.Property(x => x.ProfileName).HasMaxLength(200);
        builder.Property(x => x.ErrorMessage).HasMaxLength(2000);
        builder.HasOne(x => x.DiscoveryRun)
            .WithMany(x => x.QueryRuns)
            .HasForeignKey(x => x.DiscoveryRunId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(x => new { x.DiscoveryRunId, x.ProviderName });
        builder.HasIndex(x => x.Family);
    }
}

public sealed class AiUsageRecordConfiguration : IEntityTypeConfiguration<AiUsageRecord>
{
    public void Configure(EntityTypeBuilder<AiUsageRecord> builder)
    {
        builder.ToTable("AiUsageRecords");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Provider).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Model).HasMaxLength(100).IsRequired();
        builder.Property(x => x.ErrorMessage).HasMaxLength(2000);
        builder.Property(x => x.EstimatedCost).HasPrecision(18, 6);
        builder.HasIndex(x => x.RequestedAt);
        builder.HasIndex(x => x.Success);
        builder.HasIndex(x => x.JobId);
        builder.HasIndex(x => x.OperationType);
    }
}

public sealed class CvVersionConfiguration : IEntityTypeConfiguration<CvVersion>
{
    public void Configure(EntityTypeBuilder<CvVersion> builder)
    {
        builder.ToTable("CvVersions");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.FileName).HasMaxLength(260).IsRequired();
        builder.Property(x => x.StorageKey).HasMaxLength(500).IsRequired();
        builder.Property(x => x.ContentType).HasMaxLength(200).IsRequired();
        builder.Property(x => x.GeneratedBy).HasMaxLength(100);
        builder.Property(x => x.Model).HasMaxLength(100);
        builder.Property(x => x.ContentHash).HasMaxLength(128).IsRequired();
        builder.Property(x => x.Notes).HasMaxLength(2000);
        builder.HasOne(x => x.CandidateProfile).WithMany().HasForeignKey(x => x.CandidateProfileId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.SourceCv).WithMany().HasForeignKey(x => x.SourceCvId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Job).WithMany().HasForeignKey(x => x.JobId).OnDelete(DeleteBehavior.SetNull);
        builder.HasIndex(x => new { x.JobId, x.SourceCvId, x.ContentHash });
        builder.HasIndex(x => x.Status);
    }
}

public sealed class CandidateFactConfiguration : IEntityTypeConfiguration<CandidateFact>
{
    public void Configure(EntityTypeBuilder<CandidateFact> builder)
    {
        builder.ToTable("CandidateFacts");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Label).HasMaxLength(300).IsRequired();
        builder.Property(x => x.Value).IsRequired();
        builder.Property(x => x.Notes).HasMaxLength(2000);
        builder.HasOne(x => x.CandidateProfile).WithMany().HasForeignKey(x => x.CandidateProfileId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(x => x.CandidateProfileId);
        builder.HasIndex(x => x.Verification);
        builder.HasIndex(x => x.Section);
    }
}

public sealed class CoverLetterVersionConfiguration : IEntityTypeConfiguration<CoverLetterVersion>
{
    public void Configure(EntityTypeBuilder<CoverLetterVersion> builder)
    {
        builder.ToTable("CoverLetterVersions");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Content).IsRequired();
        builder.Property(x => x.Provider).HasMaxLength(100);
        builder.Property(x => x.Model).HasMaxLength(100);
        builder.Property(x => x.ContentHash).HasMaxLength(128).IsRequired();
        builder.Property(x => x.EstimatedCost).HasPrecision(18, 6);
        builder.HasOne(x => x.CandidateProfile).WithMany().HasForeignKey(x => x.CandidateProfileId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.Job).WithMany().HasForeignKey(x => x.JobId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(x => new { x.JobId, x.Status });
    }
}

public sealed class ApplicationQueueItemConfiguration : IEntityTypeConfiguration<ApplicationQueueItem>
{
    public void Configure(EntityTypeBuilder<ApplicationQueueItem> builder)
    {
        builder.ToTable("ApplicationQueueItems");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.PriorityReason).HasMaxLength(500);
        builder.Property(x => x.LastError).HasMaxLength(2000);
        builder.HasOne(x => x.Application).WithMany().HasForeignKey(x => x.ApplicationId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(x => x.Status);
        builder.HasIndex(x => x.PriorityScore);
        builder.HasIndex(x => x.ApplicationId);
    }
}

public sealed class ApplicationEventConfiguration : IEntityTypeConfiguration<ApplicationEvent>
{
    public void Configure(EntityTypeBuilder<ApplicationEvent> builder)
    {
        builder.ToTable("ApplicationEvents");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Source).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Notes).HasMaxLength(4000);
        builder.HasOne(x => x.Application).WithMany(x => x.Events).HasForeignKey(x => x.ApplicationId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(x => x.ApplicationId);
        builder.HasIndex(x => x.EventType);
        builder.HasIndex(x => x.OccurredAt);
    }
}

public sealed class JobSearchProfileConfiguration : IEntityTypeConfiguration<JobSearchProfile>
{
    public void Configure(EntityTypeBuilder<JobSearchProfile> builder)
    {
        builder.ToTable("JobSearchProfiles");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Name).HasMaxLength(200).IsRequired();
        builder.Property(x => x.TitlesJson).HasMaxLength(8000).IsRequired();
        builder.Property(x => x.RequiredSkillsJson).HasMaxLength(8000).IsRequired();
        builder.Property(x => x.PreferredSkillsJson).HasMaxLength(8000).IsRequired();
        builder.Property(x => x.ExcludedKeywordsJson).HasMaxLength(8000).IsRequired();
        builder.Property(x => x.LocationsJson).HasMaxLength(8000).IsRequired();
        builder.Property(x => x.WorkModesJson).HasMaxLength(1000).IsRequired();
        builder.Property(x => x.SourcesJson).HasMaxLength(4000).IsRequired();
        builder.Property(x => x.Seniority).HasMaxLength(100);
        builder.Property(x => x.MinimumSalary).HasPrecision(18, 2);
        builder.HasIndex(x => x.Enabled);
        builder.HasIndex(x => x.Priority);
    }
}

public sealed class TargetCompanyConfiguration : IEntityTypeConfiguration<TargetCompany>
{
    public void Configure(EntityTypeBuilder<TargetCompany> builder)
    {
        builder.ToTable("TargetCompanies");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Name).HasMaxLength(200).IsRequired();
        builder.Property(x => x.CareersUrl).HasMaxLength(1000);
        builder.Property(x => x.DetectedProvider).HasMaxLength(100);
        builder.Property(x => x.BoardToken).HasMaxLength(300);
        builder.HasIndex(x => x.Name).IsUnique();
        builder.HasIndex(x => new { x.Enabled, x.Priority });
    }
}

public sealed class JobSourceOccurrenceConfiguration : IEntityTypeConfiguration<JobSourceOccurrence>
{
    public void Configure(EntityTypeBuilder<JobSourceOccurrence> builder)
    {
        builder.ToTable("JobSourceOccurrences");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Source).HasMaxLength(100).IsRequired();
        builder.Property(x => x.ExternalId).HasMaxLength(200).IsRequired();
        builder.Property(x => x.SourceUrl).HasMaxLength(1000);
        builder.Property(x => x.RawMetadataJson).HasMaxLength(8000);
        builder.HasOne(x => x.Job).WithMany(x => x.SourceOccurrences).HasForeignKey(x => x.JobId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(x => new { x.JobId, x.Source, x.ExternalId }).IsUnique();
        builder.HasIndex(x => new { x.Source, x.ExternalId });
    }
}

public sealed class DailyJobAgentRunConfiguration : IEntityTypeConfiguration<DailyJobAgentRun>
{
    public void Configure(EntityTypeBuilder<DailyJobAgentRun> builder)
    {
        builder.ToTable("DailyJobAgentRuns");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Summary).HasMaxLength(4000);
        builder.Property(x => x.ErrorSummary).HasMaxLength(4000);
        builder.HasIndex(x => x.StartedAt);
        builder.HasIndex(x => x.Status);
    }
}

public sealed class DailyActionItemConfiguration : IEntityTypeConfiguration<DailyActionItem>
{
    public void Configure(EntityTypeBuilder<DailyActionItem> builder)
    {
        builder.ToTable("DailyActionItems");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Title).HasMaxLength(500).IsRequired();
        builder.Property(x => x.Reason).HasMaxLength(2000).IsRequired();
        builder.HasIndex(x => new { x.Date, x.Status, x.Priority });
        builder.HasIndex(x => x.ApplicationId);
        builder.HasIndex(x => x.JobId);
    }
}

public sealed class MatchingOptimizationSuggestionConfiguration : IEntityTypeConfiguration<MatchingOptimizationSuggestion>
{
    public void Configure(EntityTypeBuilder<MatchingOptimizationSuggestion> builder)
    {
        builder.ToTable("MatchingOptimizationSuggestions");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.ParameterName).HasMaxLength(200).IsRequired();
        builder.Property(x => x.CurrentValue).HasMaxLength(2000).IsRequired();
        builder.Property(x => x.SuggestedValue).HasMaxLength(2000).IsRequired();
        builder.Property(x => x.Reason).HasMaxLength(4000).IsRequired();
        builder.Property(x => x.ObservedMetricsJson).HasMaxLength(8000).IsRequired();
        builder.Property(x => x.ExpectedEffect).HasMaxLength(2000);
        builder.HasIndex(x => x.Status);
        builder.HasIndex(x => x.CreatedAt);
    }
}

public sealed class MatchingConfigurationVersionConfiguration : IEntityTypeConfiguration<MatchingConfigurationVersion>
{
    public void Configure(EntityTypeBuilder<MatchingConfigurationVersion> builder)
    {
        builder.ToTable("MatchingConfigurationVersions");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.ConfigurationJson).HasMaxLength(8000).IsRequired();
        builder.Property(x => x.Reason).HasMaxLength(4000).IsRequired();
        builder.Property(x => x.CreatedBy).HasMaxLength(100).IsRequired();
        builder.HasIndex(x => x.Version).IsUnique();
        builder.HasIndex(x => x.IsActive);
    }
}

public sealed class ApplicationResponseConfiguration : IEntityTypeConfiguration<ApplicationResponse>
{
    public void Configure(EntityTypeBuilder<ApplicationResponse> builder)
    {
        builder.ToTable("ApplicationResponses");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.ExternalReference).HasMaxLength(500);
        builder.Property(x => x.Source).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Sender).HasMaxLength(300);
        builder.Property(x => x.Subject).HasMaxLength(500);
        builder.Property(x => x.Snippet).HasMaxLength(1000);
        builder.HasOne(x => x.Application).WithMany().HasForeignKey(x => x.ApplicationId).OnDelete(DeleteBehavior.SetNull);
        builder.HasIndex(x => x.ApplicationId);
        builder.HasIndex(x => new { x.Status, x.ReceivedAt });
    }
}

public sealed class AppNotificationConfiguration : IEntityTypeConfiguration<AppNotification>
{
    public void Configure(EntityTypeBuilder<AppNotification> builder)
    {
        builder.ToTable("AppNotifications");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Title).HasMaxLength(500).IsRequired();
        builder.Property(x => x.Message).HasMaxLength(2000).IsRequired();
        builder.HasIndex(x => new { x.IsRead, x.CreatedAt });
    }
}

public sealed class ApplicationSnapshotConfiguration : IEntityTypeConfiguration<ApplicationSnapshot>
{
    public void Configure(EntityTypeBuilder<ApplicationSnapshot> builder)
    {
        builder.ToTable("ApplicationSnapshots");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.JobTitle).HasMaxLength(300).IsRequired();
        builder.Property(x => x.Company).HasMaxLength(200).IsRequired();
        builder.Property(x => x.JobContentHash).HasMaxLength(128).IsRequired();
        builder.Property(x => x.AnswersJson).HasMaxLength(16000);
        builder.Property(x => x.Provider).HasMaxLength(100);
        builder.Property(x => x.SnapshotJson).HasMaxLength(16000).IsRequired();
        builder.HasOne(x => x.Application).WithMany().HasForeignKey(x => x.ApplicationId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(x => x.ApplicationId).IsUnique();
        builder.HasIndex(x => x.MatchingConfigurationVersionId);
    }
}

public sealed class JobSourceHealthRecordConfiguration : IEntityTypeConfiguration<JobSourceHealthRecord>
{
    public void Configure(EntityTypeBuilder<JobSourceHealthRecord> builder)
    {
        builder.ToTable("JobSourceHealthRecords");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.SourceName).HasMaxLength(100).IsRequired();
        builder.Property(x => x.LastError).HasMaxLength(2000);
        builder.HasIndex(x => x.SourceName).IsUnique();
        builder.HasIndex(x => x.CircuitOpenUntil);
    }
}

public sealed class AiResultCacheEntryConfiguration : IEntityTypeConfiguration<AiResultCacheEntry>
{
    public void Configure(EntityTypeBuilder<AiResultCacheEntry> builder)
    {
        builder.ToTable("AiResultCacheEntries");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.CacheKey).HasMaxLength(500).IsRequired();
        builder.Property(x => x.PromptVersion).HasMaxLength(100).IsRequired();
        builder.Property(x => x.ResultJson).IsRequired();
        builder.HasIndex(x => x.CacheKey).IsUnique();
        builder.HasIndex(x => x.ExpiresAt);
    }
}
