using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JobAgent.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Phase5_DailyAgentDiscoveryOptimization : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AvailabilityStatus",
                table: "Jobs",
                type: "character varying(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateTime>(
                name: "ClosedAt",
                table: "Jobs",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "FirstSeenAt",
                table: "Jobs",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<DateTime>(
                name: "LastSeenAt",
                table: "Jobs",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<DateTime>(
                name: "LastVerifiedAt",
                table: "Jobs",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PriorityReasonJson",
                table: "Jobs",
                type: "character varying(4000)",
                maxLength: 4000,
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "PriorityScore",
                table: "Jobs",
                type: "double precision",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "SearchProfileId",
                table: "Jobs",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TargetCompanyId",
                table: "Jobs",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PromptVersion",
                table: "CvVersions",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PromptVersion",
                table: "CoverLetterVersions",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ApplicationSnapshotId",
                table: "Applications",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "MatchingConfigurationVersionId",
                table: "Applications",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "AiResultCacheEntries",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CacheKey = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    OperationType = table.Column<int>(type: "integer", nullable: false),
                    PromptVersion = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    ResultJson = table.Column<string>(type: "text", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ExpiresAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AiResultCacheEntries", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ApplicationResponses",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ApplicationId = table.Column<Guid>(type: "uuid", nullable: true),
                    ExternalReference = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Source = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Sender = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    Subject = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Snippet = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    ReceivedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Classification = table.Column<int>(type: "integer", nullable: false),
                    Confidence = table.Column<double>(type: "double precision", nullable: false),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    ProposedOutcome = table.Column<int>(type: "integer", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ApplicationResponses", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ApplicationResponses_Applications_ApplicationId",
                        column: x => x.ApplicationId,
                        principalTable: "Applications",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "ApplicationSnapshots",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ApplicationId = table.Column<Guid>(type: "uuid", nullable: false),
                    JobTitle = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    Company = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    JobContentHash = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    FinalScore = table.Column<int>(type: "integer", nullable: true),
                    DeterministicScore = table.Column<int>(type: "integer", nullable: true),
                    AiFitScore = table.Column<int>(type: "integer", nullable: true),
                    MatchingConfigurationVersionId = table.Column<Guid>(type: "uuid", nullable: true),
                    CvVersionId = table.Column<Guid>(type: "uuid", nullable: true),
                    CoverLetterVersionId = table.Column<Guid>(type: "uuid", nullable: true),
                    AnswersJson = table.Column<string>(type: "character varying(16000)", maxLength: 16000, nullable: true),
                    Provider = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    SubmittedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    SnapshotJson = table.Column<string>(type: "character varying(16000)", maxLength: 16000, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ApplicationSnapshots", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ApplicationSnapshots_Applications_ApplicationId",
                        column: x => x.ApplicationId,
                        principalTable: "Applications",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AppNotifications",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Type = table.Column<int>(type: "integer", nullable: false),
                    Title = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    Message = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    JobId = table.Column<Guid>(type: "uuid", nullable: true),
                    ApplicationId = table.Column<Guid>(type: "uuid", nullable: true),
                    IsRead = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppNotifications", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "DailyActionItems",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    Type = table.Column<int>(type: "integer", nullable: false),
                    JobId = table.Column<Guid>(type: "uuid", nullable: true),
                    ApplicationId = table.Column<Guid>(type: "uuid", nullable: true),
                    Priority = table.Column<int>(type: "integer", nullable: false),
                    Title = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    Reason = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CompletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DailyActionItems", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "DailyJobAgentRuns",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    StartedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CompletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    JobsDiscovered = table.Column<int>(type: "integer", nullable: false),
                    NewJobs = table.Column<int>(type: "integer", nullable: false),
                    QualifiedJobs = table.Column<int>(type: "integer", nullable: false),
                    HighPriorityJobs = table.Column<int>(type: "integer", nullable: false),
                    ActionsCreated = table.Column<int>(type: "integer", nullable: false),
                    Summary = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    ErrorSummary = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DailyJobAgentRuns", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "JobSearchProfiles",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Enabled = table.Column<bool>(type: "boolean", nullable: false),
                    TitlesJson = table.Column<string>(type: "character varying(8000)", maxLength: 8000, nullable: false),
                    RequiredSkillsJson = table.Column<string>(type: "character varying(8000)", maxLength: 8000, nullable: false),
                    PreferredSkillsJson = table.Column<string>(type: "character varying(8000)", maxLength: 8000, nullable: false),
                    ExcludedKeywordsJson = table.Column<string>(type: "character varying(8000)", maxLength: 8000, nullable: false),
                    LocationsJson = table.Column<string>(type: "character varying(8000)", maxLength: 8000, nullable: false),
                    WorkModesJson = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    MinimumSalary = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    Seniority = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    SourcesJson = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    Priority = table.Column<int>(type: "integer", nullable: false),
                    LastRunAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    LastJobsFound = table.Column<int>(type: "integer", nullable: false),
                    LastNewJobs = table.Column<int>(type: "integer", nullable: false),
                    LastQualifiedJobs = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_JobSearchProfiles", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "JobSourceHealthRecords",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SourceName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    LastSuccessAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    LastFailureAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    SuccessCount = table.Column<int>(type: "integer", nullable: false),
                    FailureCount = table.Column<int>(type: "integer", nullable: false),
                    LastDurationMs = table.Column<long>(type: "bigint", nullable: true),
                    LastJobsReturned = table.Column<int>(type: "integer", nullable: false),
                    LastError = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    CircuitOpenUntil = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_JobSourceHealthRecords", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "JobSourceOccurrences",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    JobId = table.Column<Guid>(type: "uuid", nullable: false),
                    Source = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    ExternalId = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    SourceUrl = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    FirstSeenAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    LastSeenAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    PostedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    RawMetadataJson = table.Column<string>(type: "character varying(8000)", maxLength: 8000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_JobSourceOccurrences", x => x.Id);
                    table.ForeignKey(
                        name: "FK_JobSourceOccurrences_Jobs_JobId",
                        column: x => x.JobId,
                        principalTable: "Jobs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "MatchingConfigurationVersions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Version = table.Column<int>(type: "integer", nullable: false),
                    ConfigurationJson = table.Column<string>(type: "character varying(8000)", maxLength: 8000, nullable: false),
                    Reason = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ActivatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CreatedBy = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MatchingConfigurationVersions", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "MatchingOptimizationSuggestions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ParameterName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    CurrentValue = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    SuggestedValue = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    Reason = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    SampleSize = table.Column<int>(type: "integer", nullable: false),
                    ObservedMetricsJson = table.Column<string>(type: "character varying(8000)", maxLength: 8000, nullable: false),
                    ExpectedEffect = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    Confidence = table.Column<double>(type: "double precision", nullable: false),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ReviewedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MatchingOptimizationSuggestions", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "TargetCompanies",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    CareersUrl = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    Preferred = table.Column<bool>(type: "boolean", nullable: false),
                    Priority = table.Column<int>(type: "integer", nullable: false),
                    Enabled = table.Column<bool>(type: "boolean", nullable: false),
                    DetectedProvider = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    BoardToken = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    LastCheckedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TargetCompanies", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Jobs_PriorityScore",
                table: "Jobs",
                column: "PriorityScore");

            migrationBuilder.CreateIndex(
                name: "IX_Jobs_SearchProfileId",
                table: "Jobs",
                column: "SearchProfileId");

            migrationBuilder.CreateIndex(
                name: "IX_Jobs_TargetCompanyId",
                table: "Jobs",
                column: "TargetCompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_Applications_ApplicationSnapshotId",
                table: "Applications",
                column: "ApplicationSnapshotId");

            migrationBuilder.CreateIndex(
                name: "IX_Applications_MatchingConfigurationVersionId",
                table: "Applications",
                column: "MatchingConfigurationVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_AiResultCacheEntries_CacheKey",
                table: "AiResultCacheEntries",
                column: "CacheKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AiResultCacheEntries_ExpiresAt",
                table: "AiResultCacheEntries",
                column: "ExpiresAt");

            migrationBuilder.CreateIndex(
                name: "IX_ApplicationResponses_ApplicationId",
                table: "ApplicationResponses",
                column: "ApplicationId");

            migrationBuilder.CreateIndex(
                name: "IX_ApplicationResponses_Status_ReceivedAt",
                table: "ApplicationResponses",
                columns: new[] { "Status", "ReceivedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ApplicationSnapshots_ApplicationId",
                table: "ApplicationSnapshots",
                column: "ApplicationId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ApplicationSnapshots_MatchingConfigurationVersionId",
                table: "ApplicationSnapshots",
                column: "MatchingConfigurationVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_AppNotifications_IsRead_CreatedAt",
                table: "AppNotifications",
                columns: new[] { "IsRead", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_DailyActionItems_ApplicationId",
                table: "DailyActionItems",
                column: "ApplicationId");

            migrationBuilder.CreateIndex(
                name: "IX_DailyActionItems_Date_Status_Priority",
                table: "DailyActionItems",
                columns: new[] { "Date", "Status", "Priority" });

            migrationBuilder.CreateIndex(
                name: "IX_DailyActionItems_JobId",
                table: "DailyActionItems",
                column: "JobId");

            migrationBuilder.CreateIndex(
                name: "IX_DailyJobAgentRuns_StartedAt",
                table: "DailyJobAgentRuns",
                column: "StartedAt");

            migrationBuilder.CreateIndex(
                name: "IX_DailyJobAgentRuns_Status",
                table: "DailyJobAgentRuns",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_JobSearchProfiles_Enabled",
                table: "JobSearchProfiles",
                column: "Enabled");

            migrationBuilder.CreateIndex(
                name: "IX_JobSearchProfiles_Priority",
                table: "JobSearchProfiles",
                column: "Priority");

            migrationBuilder.CreateIndex(
                name: "IX_JobSourceHealthRecords_CircuitOpenUntil",
                table: "JobSourceHealthRecords",
                column: "CircuitOpenUntil");

            migrationBuilder.CreateIndex(
                name: "IX_JobSourceHealthRecords_SourceName",
                table: "JobSourceHealthRecords",
                column: "SourceName",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_JobSourceOccurrences_JobId_Source_ExternalId",
                table: "JobSourceOccurrences",
                columns: new[] { "JobId", "Source", "ExternalId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_JobSourceOccurrences_Source_ExternalId",
                table: "JobSourceOccurrences",
                columns: new[] { "Source", "ExternalId" });

            migrationBuilder.CreateIndex(
                name: "IX_MatchingConfigurationVersions_IsActive",
                table: "MatchingConfigurationVersions",
                column: "IsActive");

            migrationBuilder.CreateIndex(
                name: "IX_MatchingConfigurationVersions_Version",
                table: "MatchingConfigurationVersions",
                column: "Version",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MatchingOptimizationSuggestions_CreatedAt",
                table: "MatchingOptimizationSuggestions",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_MatchingOptimizationSuggestions_Status",
                table: "MatchingOptimizationSuggestions",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_TargetCompanies_Enabled_Priority",
                table: "TargetCompanies",
                columns: new[] { "Enabled", "Priority" });

            migrationBuilder.CreateIndex(
                name: "IX_TargetCompanies_Name",
                table: "TargetCompanies",
                column: "Name",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AiResultCacheEntries");

            migrationBuilder.DropTable(
                name: "ApplicationResponses");

            migrationBuilder.DropTable(
                name: "ApplicationSnapshots");

            migrationBuilder.DropTable(
                name: "AppNotifications");

            migrationBuilder.DropTable(
                name: "DailyActionItems");

            migrationBuilder.DropTable(
                name: "DailyJobAgentRuns");

            migrationBuilder.DropTable(
                name: "JobSearchProfiles");

            migrationBuilder.DropTable(
                name: "JobSourceHealthRecords");

            migrationBuilder.DropTable(
                name: "JobSourceOccurrences");

            migrationBuilder.DropTable(
                name: "MatchingConfigurationVersions");

            migrationBuilder.DropTable(
                name: "MatchingOptimizationSuggestions");

            migrationBuilder.DropTable(
                name: "TargetCompanies");

            migrationBuilder.DropIndex(
                name: "IX_Jobs_PriorityScore",
                table: "Jobs");

            migrationBuilder.DropIndex(
                name: "IX_Jobs_SearchProfileId",
                table: "Jobs");

            migrationBuilder.DropIndex(
                name: "IX_Jobs_TargetCompanyId",
                table: "Jobs");

            migrationBuilder.DropIndex(
                name: "IX_Applications_ApplicationSnapshotId",
                table: "Applications");

            migrationBuilder.DropIndex(
                name: "IX_Applications_MatchingConfigurationVersionId",
                table: "Applications");

            migrationBuilder.DropColumn(
                name: "AvailabilityStatus",
                table: "Jobs");

            migrationBuilder.DropColumn(
                name: "ClosedAt",
                table: "Jobs");

            migrationBuilder.DropColumn(
                name: "FirstSeenAt",
                table: "Jobs");

            migrationBuilder.DropColumn(
                name: "LastSeenAt",
                table: "Jobs");

            migrationBuilder.DropColumn(
                name: "LastVerifiedAt",
                table: "Jobs");

            migrationBuilder.DropColumn(
                name: "PriorityReasonJson",
                table: "Jobs");

            migrationBuilder.DropColumn(
                name: "PriorityScore",
                table: "Jobs");

            migrationBuilder.DropColumn(
                name: "SearchProfileId",
                table: "Jobs");

            migrationBuilder.DropColumn(
                name: "TargetCompanyId",
                table: "Jobs");

            migrationBuilder.DropColumn(
                name: "PromptVersion",
                table: "CvVersions");

            migrationBuilder.DropColumn(
                name: "PromptVersion",
                table: "CoverLetterVersions");

            migrationBuilder.DropColumn(
                name: "ApplicationSnapshotId",
                table: "Applications");

            migrationBuilder.DropColumn(
                name: "MatchingConfigurationVersionId",
                table: "Applications");
        }
    }
}
