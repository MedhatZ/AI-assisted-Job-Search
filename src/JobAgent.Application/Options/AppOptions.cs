namespace JobAgent.Application.Options;

public sealed class MatchingOptions
{
    public const string SectionName = "Matching";

    public int ApplyThreshold { get; set; } = 85;
    public int ReviewThreshold { get; set; } = 70;

    public double CoreSkillsWeight { get; set; } = 0.35;
    public double ExperienceWeight { get; set; } = 0.20;
    public double TitleWeight { get; set; } = 0.15;
    public double AdditionalSkillsWeight { get; set; } = 0.10;
    public double LocationWorkModeWeight { get; set; } = 0.10;
    public double SalaryWeight { get; set; } = 0.05;
    public double DomainWeight { get; set; } = 0.05;

    /// <summary>Weight of deterministic score in hybrid final score. Must sum with AiWeight to 1.</summary>
    public double DeterministicWeight { get; set; } = 0.60;

    /// <summary>Weight of AI fit score in hybrid final score.</summary>
    public double AiWeight { get; set; } = 0.40;
}

public sealed class FileStorageOptions
{
    public const string SectionName = "FileStorage";

    public string RootPath { get; set; } = "uploads";
    public long MaxFileSizeBytes { get; set; } = 5 * 1024 * 1024;
    public string[] AllowedExtensions { get; set; } = [".pdf", ".docx"];
}

public sealed class JobDiscoveryOptions
{
    public const string SectionName = "JobDiscovery";

    public bool Enabled { get; set; } = true;
    public string Cron { get; set; } = "0 */6 * * *";
    public string? Keywords { get; set; } = ".NET developer";
    public int MaxResults { get; set; } = 50;
    public int MaxConcurrentProviders { get; set; } = 2;

    /// <summary>Safety bound on the size of the planned query matrix.</summary>
    public int MaxQueriesPerRun { get; set; } = 400;

    /// <summary>
    /// Upper bound on queries actually executed against a single source, applied after unsupported
    /// geographies are filtered out. This is the real guard against discovery explosion.
    /// </summary>
    public int MaxQueriesPerSource { get; set; } = 80;

    /// <summary>Results requested from a searchable source per query.</summary>
    public int MaxResultsPerQuery { get; set; } = 25;
}

public sealed class AiOptions
{
    public const string SectionName = "AI";

    public bool Enabled { get; set; }
    public string Provider { get; set; } = "OpenAI";
    public string Model { get; set; } = "gpt-4o-mini";
    public string? ApiKey { get; set; }
    public string? BaseUrl { get; set; }
    public int MinimumDeterministicScore { get; set; } = 60;
    public int MaxJobsPerDiscoveryRun { get; set; } = 20;
    public int MaxDailyAnalyses { get; set; } = 100;
    public int TimeoutSeconds { get; set; } = 60;
    public int MaxRetries { get; set; } = 2;
    public decimal? InputTokenPricePer1K { get; set; }
    public decimal? OutputTokenPricePer1K { get; set; }

    public bool CvParsingEnabled { get; set; }
    public bool CvTailoringEnabled { get; set; }
    public bool CoverLetterEnabled { get; set; }
    public bool StrategyExplanationEnabled { get; set; }
    public AiLimitsOptions Limits { get; set; } = new();
}

public sealed class JobSourcesOptions
{
    public const string SectionName = "JobSources";

    public MockSourceOptions Mock { get; set; } = new();
    public RemotiveSourceOptions Remotive { get; set; } = new();
    public JobicySourceOptions Jobicy { get; set; } = new();
    public ArbeitsagenturSourceOptions Arbeitsagentur { get; set; } = new();
    public AtsBoardSourceOptions Greenhouse { get; set; } = new();
    public AtsBoardSourceOptions Lever { get; set; } = new();
    public AtsBoardSourceOptions Ashby { get; set; } = new();
}

/// <summary>Jobicy remote-jobs API — searchable via the full-text <c>tag</c> parameter.</summary>
public sealed class JobicySourceOptions
{
    public bool Enabled { get; set; }
    public string BaseUrl { get; set; } = "https://jobicy.com/api/v2/remote-jobs";

    /// <summary>Optional industry narrowing; empty widens recall at the cost of precision.</summary>
    public string? Industry { get; set; } = "dev";

    /// <summary>Upstream returns HTTP 429 when queried too quickly.</summary>
    public int MinIntervalMs { get; set; } = 1500;
    public int TimeoutSeconds { get; set; } = 30;
}

/// <summary>Bundesagentur für Arbeit Jobsuche API (Germany).</summary>
public sealed class ArbeitsagenturSourceOptions
{
    public bool Enabled { get; set; }
    public string BaseUrl { get; set; } = "https://rest.arbeitsagentur.de/jobboerse/jobsuche-service";

    /// <summary>Documented public client key for the Jobsuche service.</summary>
    public string ApiKey { get; set; } = "jobboerse-jobsuche";

    /// <summary>Search radius in km, only applied when the geo target names a city.</summary>
    public int RadiusKm { get; set; } = 50;

    /// <summary>Descriptions require a second call per posting; this bounds that cost.</summary>
    public int MaxDetailFetchesPerQuery { get; set; } = 10;
    public int MinIntervalMs { get; set; } = 250;
    public int TimeoutSeconds { get; set; } = 30;
}

public sealed class MockSourceOptions
{
    public bool Enabled { get; set; } = true;
}

public sealed class RemotiveSourceOptions
{
    public bool Enabled { get; set; }
    public string BaseUrl { get; set; } = "https://remotive.com/api/remote-jobs";
    public string? Category { get; set; } = "software-dev";
    public string? Search { get; set; }
    public int TimeoutSeconds { get; set; } = 30;
}

public sealed class AtsBoardSourceOptions
{
    public bool Enabled { get; set; }
    public int TimeoutSeconds { get; set; } = 30;

    /// <summary>
    /// Optional static board tokens (in addition to Target Companies).
    /// Greenhouse/Lever/Ashby public Job Board APIs are board/company scoped and cannot discover without these.
    /// </summary>
    public List<AtsConfiguredBoard> Boards { get; set; } = [];

    /// <summary>Maximum jobs to ingest per board during a discovery run.</summary>
    public int MaxJobsPerBoard { get; set; } = 35;
}

public sealed class AtsConfiguredBoard
{
    public string Token { get; set; } = string.Empty;
    public string? CompanyName { get; set; }
}

public sealed class HangfireOptions
{
    public const string SectionName = "Hangfire";

    public bool DashboardEnabled { get; set; }
    public string DashboardPath { get; set; } = "/hangfire";
}

public sealed class AnswerMatchingOptions
{
    public const string SectionName = "AnswerMatching";

    public double MinimumConfidence { get; set; } = 0.55;
}

public sealed class ApplicationAutomationOptions
{
    public const string SectionName = "ApplicationAutomation";

    public bool Enabled { get; set; }
    public bool Headless { get; set; } = true;
    public string Browser { get; set; } = "Chromium";
    public bool DryRunByDefault { get; set; } = true;
    public bool AutoSubmitEnabled { get; set; }
    public bool BackgroundExecutionEnabled { get; set; }
    /// <summary>Explicit final kill switch for any action that submits an application externally.</summary>
    public bool ExternalSubmissionEnabled { get; set; }
    public double AnswerConfidenceThreshold { get; set; } = 0.85;
    public int NavigationTimeoutSeconds { get; set; } = 30;
    public int ActionTimeoutSeconds { get; set; } = 15;
    public int MaxConcurrentApplications { get; set; } = 1;
    public bool ScreenshotEnabled { get; set; } = true;
    public int MaxTransientRetries { get; set; } = 2;
}

public sealed class ApplicationProvidersOptions
{
    public const string SectionName = "ApplicationProviders";

    public ProviderToggleOptions Greenhouse { get; set; } = new() { Enabled = true };
    public ProviderToggleOptions Lever { get; set; } = new() { Enabled = true };
    public ProviderToggleOptions Ashby { get; set; } = new() { Enabled = true };
    public ProviderToggleOptions Generic { get; set; } = new() { Enabled = true };
    public ProviderToggleOptions Workday { get; set; } = new() { Enabled = true, AutoSubmitAllowed = false };
}

public sealed class ProviderToggleOptions
{
    public bool Enabled { get; set; } = true;
    public bool AutoSubmitAllowed { get; set; }
}

public sealed class Phase4Options
{
    public const string SectionName = "Phase4";

    public bool CvTailoringEnabled { get; set; }
    public bool CoverLetterEnabled { get; set; }
    public bool OutcomeAnalyticsEnabled { get; set; } = true;
    public bool InterviewProbabilityEnabled { get; set; } = true;
    public int AnalyticsMinimumSampleSize { get; set; } = 5;
}

public sealed class ApplicationQueueOptions
{
    public const string SectionName = "ApplicationQueue";

    public bool Enabled { get; set; } = true;
    public int MaxConcurrent { get; set; } = 1;
    public int MaxAttempts { get; set; } = 2;
    public int RetryDelayMinutes { get; set; } = 15;
    public string Cron { get; set; } = "*/5 * * * *";
}

public sealed class Phase5Options
{
    public const string SectionName = "Phase5";

    public int PriorityAlertThreshold { get; set; } = 90;
    public int AnalyticsMinimumSampleSize { get; set; } = 5;
    public int FollowUpDays { get; set; } = 7;
    public int NoResponseDisplayDays { get; set; } = 14;
    public string DailyAgentCron { get; set; } = "0 7 * * *";
    public bool DailyAgentEnabled { get; set; } = true;
    public string TargetCompanyDiscoveryCron { get; set; } = "0 */6 * * *";
    public string AvailabilityVerificationCron { get; set; } = "0 3 * * *";
    public int CircuitBreakerFailures { get; set; } = 3;
    public int CircuitBreakerMinutes { get; set; } = 30;
    public string OpenAiCvTailoringPromptVersion { get; set; } = "cv-tailor-v1";
    public string OpenAiCoverLetterPromptVersion { get; set; } = "cover-v1";
}

public sealed class AiLimitsOptions
{
    public int JobAnalysis { get; set; } = 100;
    public int CvTailoring { get; set; } = 10;
    public int CoverLetter { get; set; } = 10;
    public int ResponseClassification { get; set; } = 50;
}

public sealed class SecurityOptions
{
    public const string SectionName = "Security";
    public string JwtIssuer { get; set; } = "JobAgent";
    public string JwtAudience { get; set; } = "JobAgent";
    public string JwtSigningKey { get; set; } = string.Empty;
    public bool SingleUserMode { get; set; } = true;
    public bool RequireAuthInDevelopment { get; set; }
}

public sealed class BootstrapOptions
{
    public const string SectionName = "Bootstrap";
    public string AdminEmail { get; set; } = string.Empty;
    public string AdminPassword { get; set; } = string.Empty;
}

public sealed class DatabaseOptions
{
    public const string SectionName = "Database";
    public bool AutoMigrate { get; set; }
}

public sealed class MailboxOptions
{
    public const string SectionName = "Mailbox";
    public bool Enabled { get; set; }
    public bool AutoConfirmOutcomes { get; set; }
    /// <summary>Only for local development and automated tests; production refuses this provider.</summary>
    public bool UseMockProvider { get; set; } = true;
    public int InitialLookbackDays { get; set; } = 30;
    public string SyncCron { get; set; } = "0 */6 * * *";
    public string GoogleClientId { get; set; } = string.Empty;
    public string GoogleClientSecret { get; set; } = string.Empty;
    public string MicrosoftClientId { get; set; } = string.Empty;
    public string MicrosoftClientSecret { get; set; } = string.Empty;
}

public sealed class ProductionTestOptions
{
    public const string SectionName = "ProductionTest";
    /// <summary>Initial real-world soak mode. This always prevents external submissions.</summary>
    public bool Enabled { get; set; } = true;
}

public sealed class BackupOptions
{
    public const string SectionName = "Backup";
    public bool Enabled { get; set; }
    public string Cron { get; set; } = "0 2 * * *";
    public int RetentionDays { get; set; } = 14;
    public string Path { get; set; } = "backups";
    public bool Encrypt { get; set; }
}

public sealed class RetentionOptions
{
    public const string SectionName = "Retention";
    public int AiCacheDays { get; set; } = 30;
    public int ScreenshotDays { get; set; } = 30;
    public bool DryRun { get; set; } = true;
}

public sealed class OpenTelemetryOptions
{
    public const string SectionName = "OpenTelemetry";
    public bool Enabled { get; set; }
}

public sealed class PersonalModeOptions
{
    public const string SectionName = "PersonalMode";

    public bool Enabled { get; set; }
    public bool DailyRunEnabled { get; set; } = true;
    public string DailyRunCron { get; set; } = "0 7 * * *";
    public int TopJobsCount { get; set; } = 10;
    public int DryRunBudgetPerDay { get; set; } = 5;
    public int MinFinalScore { get; set; } = 55;
}
