using JobAgent.Application.Automation;
using JobAgent.Domain.Enums;

namespace JobAgent.Application.DTOs;

public sealed record CandidateSkillDto(
    Guid SkillId,
    string SkillName,
    decimal YearsOfExperience,
    ProficiencyLevel ProficiencyLevel,
    bool IsCore);

public sealed record CandidateProfileDto(
    Guid Id,
    string FullName,
    string CurrentTitle,
    decimal YearsOfExperience,
    WorkMode PreferredWorkMode,
    IReadOnlyList<string> PreferredLocations,
    decimal? MinimumSalary,
    string? Currency,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    IReadOnlyList<CandidateSkillDto> Skills);

public sealed record UpsertCandidateProfileRequest(
    string FullName,
    string CurrentTitle,
    decimal YearsOfExperience,
    WorkMode PreferredWorkMode,
    IReadOnlyList<string> PreferredLocations,
    decimal? MinimumSalary,
    string? Currency);

public sealed record SetCandidateSkillsRequest(IReadOnlyList<SetCandidateSkillItem> Skills);

public sealed record SetCandidateSkillItem(
    Guid? SkillId,
    string? SkillName,
    decimal YearsOfExperience,
    ProficiencyLevel ProficiencyLevel,
    bool IsCore);

public sealed record SkillDto(Guid Id, string Name);

public sealed record CreateSkillRequest(string Name);

public sealed record CvDto(
    Guid Id,
    Guid CandidateProfileId,
    string FileName,
    string ContentType,
    long FileSizeBytes,
    bool IsPrimary,
    DateTime UploadedAt);

public sealed record JobListItemDto(
    Guid Id,
    string Title,
    string Company,
    string? Location,
    WorkMode WorkMode,
    string Source,
    int? MatchScore,
    int? DeterministicScore,
    int? AiFitScore,
    MatchDecision? Decision,
    ApplicationStatus? Status,
    bool HasAiAnalysis,
    DateTime DiscoveredAt,
    JobCandidateRelevance? Relevance = null,
    string? RelevanceReason = null);

public sealed record JobDetailDto(
    Guid Id,
    string ExternalId,
    string Source,
    string Title,
    string Company,
    string? Location,
    WorkMode WorkMode,
    string Description,
    string? ApplicationUrl,
    decimal? SalaryMin,
    decimal? SalaryMax,
    string? Currency,
    DateTime? PostedAt,
    DateTime DiscoveredAt,
    JobMatchDto? Match,
    ApplicationDto? Application,
    JobAiAnalysisDto? AiAnalysis);

public sealed record JobMatchDto(
    Guid Id,
    Guid JobId,
    int Score,
    int DeterministicScore,
    int? AiFitScore,
    double? AiConfidence,
    MatchDecision Decision,
    string Explanation,
    IReadOnlyList<string> MatchingSkills,
    IReadOnlyList<string> MissingSkills,
    bool IsBlocked,
    string? BlockReason,
    bool IsManualOverride,
    DateTime CreatedAt,
    DateTime UpdatedAt);

public sealed record JobAiAnalysisDto(
    Guid Id,
    Guid JobId,
    string Provider,
    string Model,
    int FitScore,
    MatchDecision Recommendation,
    string Summary,
    IReadOnlyList<string> StrongMatches,
    IReadOnlyList<string> MissingSkills,
    IReadOnlyList<string> Blockers,
    IReadOnlyList<string> Risks,
    string SeniorityFit,
    string LocationFit,
    string SalaryFit,
    double Confidence,
    int? PromptTokens,
    int? CompletionTokens,
    int? TotalTokens,
    decimal? EstimatedCost,
    long DurationMs,
    AiAnalysisStatus Status,
    string? ErrorMessage,
    DateTime CreatedAt);

public sealed record ApplicationDto(
    Guid Id,
    Guid JobId,
    ApplicationStatus Status,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    string? Provider = null,
    Guid? SelectedCvId = null,
    DateTime? ReadyForSubmitAt = null,
    DateTime? AppliedAt = null,
    string? FailureCode = null,
    string? FailureMessage = null);

public sealed record ApplicationDetailDto(
    Guid Id,
    Guid JobId,
    ApplicationStatus Status,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    string? Provider,
    Guid? SelectedCvId,
    string? SelectedCvFileName,
    DateTime? ReadyForSubmitAt,
    DateTime? AppliedAt,
    string? FailureCode,
    string? FailureMessage,
    string? LastScreenshotUrl,
    string JobTitle,
    string Company,
    string Source,
    string? ApplicationUrl,
    int? MatchScore,
    int? DeterministicScore,
    int? AiFitScore,
    MatchDecision? Decision,
    IReadOnlyDictionary<string, string>? FilledFields,
    IReadOnlyList<ApplicationReviewItemDto> ReviewItems,
    IReadOnlyList<ApplicationAutomationRunDto> Runs,
    bool CanSubmit,
    IReadOnlyList<string> ValidationErrors,
    IReadOnlyList<string> ValidationWarnings);

public sealed record ApplicationReviewItemDto(
    Guid Id,
    Guid ApplicationId,
    Guid JobId,
    string QuestionText,
    string NormalizedQuestion,
    string? FieldType,
    string? SuggestedAnswer,
    double? MatchConfidence,
    ApplicationReviewReason Reason,
    ApplicationReviewStatus Status,
    string? ResolvedAnswer,
    string? ScreenshotUrl,
    DateTime CreatedAt,
    DateTime? ResolvedAt,
    string? JobTitle,
    string? Company);

public sealed record ApplicationAutomationRunDto(
    Guid Id,
    Guid ApplicationId,
    string Provider,
    DateTime StartedAt,
    DateTime? CompletedAt,
    AutomationRunStatus Status,
    bool DryRun,
    int StepsCompleted,
    string? FailureCode,
    string? FailureMessage,
    string? FinalUrl,
    string? ScreenshotUrl,
    DateTime CreatedAt);

public sealed record ApplicationAutomationStepDto(
    string Action,
    string? FieldName,
    AutomationStepResult Result,
    string? Message,
    long DurationMs);

public sealed record PendingReviewIssueDto(
    string QuestionText,
    ApplicationReviewReason Reason,
    string? SuggestedAnswer,
    double? MatchConfidence);

public sealed record ApplicationAutomationResultDto(
    Guid ApplicationId,
    ApplicationAutomationOutcome Outcome,
    string Provider,
    string? FailureCode,
    string? FailureMessage,
    string? FinalUrl,
    string? ScreenshotUrl,
    IReadOnlyList<ApplicationAutomationStepDto> Steps,
    IReadOnlyList<PendingReviewIssueDto> ReviewIssues,
    IReadOnlyDictionary<string, string> FilledFields);

public sealed record ResolveReviewItemRequest(
    string? ResolvedAnswer,
    bool UseSuggested = false,
    bool SaveToAnswerBank = false);

public sealed record ApplicationValidationDto(
    bool IsValid,
    IReadOnlyList<string> Errors,
    IReadOnlyList<string> Warnings);

public sealed record UpdateJobDecisionRequest(MatchDecision Decision);

public sealed record UpdateApplicationStatusRequest(ApplicationStatus Status);

public sealed record ProviderDiscoveryStatsDto(
    int Found,
    int NewJobs,
    int Duplicates,
    bool Failed,
    string? ErrorMessage = null,
    string SourceKind = "Feed",
    int DuplicatesPreRelevance = 0,
    int DotNetEvidence = 0,
    int GeoEligible = 0,
    int Relevant = 0,
    int AiCandidates = 0,
    int ApiCalls = 0,
    int QueriesExecuted = 0,
    long DurationMs = 0);

public sealed record DiscoverJobsSummaryDto(
    int Found,
    int NewJobs,
    int Duplicates,
    int Apply,
    int Review,
    int Skip,
    int Relevant = 0,
    int Irrelevant = 0,
    int AiAnalyzed = 0,
    IReadOnlyDictionary<string, ProviderDiscoveryStatsDto>? Providers = null,
    Guid? DiscoveryRunId = null)
{
    public int TotalFound => Found;
}

public sealed record JobCatalogStatsDto(
    int Discovered,
    int Relevant,
    int Irrelevant,
    int Apply,
    int Review);

public enum JobRelevanceFilter
{
    All,
    RelevantOnly,
    IrrelevantOnly
}

public sealed record DashboardMetricsDto(
    int JobsFound,
    int Qualified,
    int Apply,
    int NeedReview,
    int Skipped,
    int JobsDiscoveredToday = 0,
    int JobsDiscoveredThisWeek = 0,
    int AiAnalyzed = 0,
    int AiFailures = 0,
    double? AverageFinalScore = null,
    int AiAnalysesToday = 0,
    int TokensToday = 0,
    decimal? EstimatedCostToday = null,
    int TotalDiscovered = 0,
    int RelevantJobs = 0,
    int IrrelevantJobs = 0);

public sealed record AiUsageSummaryDto(
    int AnalysesToday,
    int AnalysesTotal,
    int TokensToday,
    int TokensTotal,
    decimal? EstimatedCostToday,
    decimal? EstimatedCostTotal,
    int FailuresToday,
    int FailuresTotal);

public sealed record DiscoveryRunDto(
    Guid Id,
    DateTime StartedAt,
    DateTime? CompletedAt,
    DiscoveryRunStatus Status,
    DiscoveryTrigger TriggeredBy,
    int ProvidersAttempted,
    int JobsFound,
    int NewJobs,
    int Duplicates,
    int AiAnalyzed,
    int ApplyCount,
    int ReviewCount,
    int SkipCount,
    string? ErrorSummary,
    IReadOnlyList<ProviderDiscoveryStatsDtoNamed> Providers,
    int DuplicatesPreRelevance = 0,
    int ApiCalls = 0,
    int QueriesExecuted = 0,
    int DotNetEvidence = 0,
    int GeoEligible = 0,
    int RelevantCount = 0,
    IReadOnlyList<DiscoveryQueryStatsDto>? Queries = null);

public sealed record ProviderDiscoveryStatsDtoNamed(
    string ProviderName,
    int Found,
    int NewJobs,
    int Duplicates,
    bool Failed,
    string? ErrorMessage,
    string SourceKind = "Feed",
    int DuplicatesPreRelevance = 0,
    int DotNetEvidence = 0,
    int GeoEligible = 0,
    int Relevant = 0,
    int AiCandidates = 0,
    int ApiCalls = 0,
    int QueriesExecuted = 0,
    long DurationMs = 0);

public sealed record DiscoveryQueryStatsDto(
    string ProviderName,
    string Family,
    string Term,
    string GeoLabel,
    string? ProfileName,
    int Fetched,
    int UniqueNew,
    int DotNetEvidence,
    int GeoEligible,
    int Relevant,
    int ApiCalls,
    long DurationMs,
    bool Failed,
    string? ErrorMessage);

public sealed record ApplicationAnswerDto(
    Guid Id,
    string Question,
    string Answer,
    AnswerCategory Category,
    bool IsVerified,
    DateTime CreatedAt,
    DateTime UpdatedAt);

public sealed record UpsertApplicationAnswerRequest(
    string Question,
    string Answer,
    AnswerCategory Category,
    bool IsVerified);

public sealed record MatchAnswerRequest(string Question);

public sealed record MatchAnswerResponse(
    Guid? AnswerId,
    string? Question,
    string? Answer,
    AnswerCategory? Category,
    double Confidence,
    bool NeedsReview,
    string Status);

public sealed record RuntimeSettingsDto(
    JobDiscoverySettingsDto JobDiscovery,
    AiSettingsDto Ai,
    MatchingSettingsDto Matching,
    JobSourcesSettingsDto JobSources,
    ApplicationAutomationSettingsDto ApplicationAutomation);

public sealed record ApplicationAutomationSettingsDto(
    bool Enabled,
    bool DryRunByDefault,
    bool AutoSubmitEnabled,
    bool BackgroundExecutionEnabled,
    double AnswerConfidenceThreshold,
    bool ScreenshotEnabled,
    int MaxConcurrentApplications);

public sealed record JobDiscoverySettingsDto(
    bool Enabled,
    string Cron,
    string? Keywords,
    int MaxResults);

public sealed record AiSettingsDto(
    bool Enabled,
    string Provider,
    string Model,
    int MinimumDeterministicScore,
    int MaxJobsPerDiscoveryRun,
    int MaxDailyAnalyses,
    bool ApiKeyConfigured);

public sealed record MatchingSettingsDto(
    int ApplyThreshold,
    int ReviewThreshold,
    double DeterministicWeight,
    double AiWeight);

public sealed record JobSourcesSettingsDto(
    bool MockEnabled,
    bool RemotiveEnabled);

public sealed record PagedResult<T>(
    IReadOnlyList<T> Items,
    int Page,
    int PageSize,
    int TotalCount);

public sealed record JobQuery(
    string? Source = null,
    MatchDecision? Decision = null,
    int? MinimumScore = null,
    int? MinimumDeterministicScore = null,
    int? MinimumAiScore = null,
    bool? AiAnalyzed = null,
    string? Company = null,
    WorkMode? WorkMode = null,
    DateTime? DiscoveredFrom = null,
    DateTime? DiscoveredTo = null,
    string? Search = null,
    string? SortBy = null,
    bool SortDesc = true,
    JobRelevanceFilter Relevance = JobRelevanceFilter.RelevantOnly,
    int Page = 1,
    int PageSize = 20);
