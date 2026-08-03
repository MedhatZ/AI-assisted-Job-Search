using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JobAgent.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Phase2_AiDiscoveryAnswers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<double>(
                name: "AiConfidence",
                table: "JobMatches",
                type: "double precision",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "AiFitScore",
                table: "JobMatches",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "DeterministicScore",
                table: "JobMatches",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "IsManualOverride",
                table: "JobMatches",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<Guid>(
                name: "LatestAiAnalysisId",
                table: "JobMatches",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "UpdatedAt",
                table: "JobMatches",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            // Backfill Phase 1 rows: deterministic score equals the previous final score.
            migrationBuilder.Sql("""
                UPDATE "JobMatches"
                SET "DeterministicScore" = "Score",
                    "UpdatedAt" = "CreatedAt"
                WHERE "DeterministicScore" = 0;
                """);

            migrationBuilder.CreateTable(
                name: "AiUsageRecords",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    JobId = table.Column<Guid>(type: "uuid", nullable: true),
                    CandidateProfileId = table.Column<Guid>(type: "uuid", nullable: true),
                    JobAiAnalysisId = table.Column<Guid>(type: "uuid", nullable: true),
                    Provider = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Model = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    RequestedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    PromptTokens = table.Column<int>(type: "integer", nullable: true),
                    CompletionTokens = table.Column<int>(type: "integer", nullable: true),
                    TotalTokens = table.Column<int>(type: "integer", nullable: true),
                    DurationMs = table.Column<long>(type: "bigint", nullable: false),
                    Success = table.Column<bool>(type: "boolean", nullable: false),
                    EstimatedCost = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: true),
                    ErrorMessage = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AiUsageRecords", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ApplicationAnswers",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Question = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    NormalizedQuestion = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    Answer = table.Column<string>(type: "text", nullable: false),
                    Category = table.Column<int>(type: "integer", nullable: false),
                    IsVerified = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ApplicationAnswers", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "DiscoveryRuns",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    StartedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CompletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    TriggeredBy = table.Column<int>(type: "integer", nullable: false),
                    ProvidersAttempted = table.Column<int>(type: "integer", nullable: false),
                    JobsFound = table.Column<int>(type: "integer", nullable: false),
                    NewJobs = table.Column<int>(type: "integer", nullable: false),
                    Duplicates = table.Column<int>(type: "integer", nullable: false),
                    AiAnalyzed = table.Column<int>(type: "integer", nullable: false),
                    ApplyCount = table.Column<int>(type: "integer", nullable: false),
                    ReviewCount = table.Column<int>(type: "integer", nullable: false),
                    SkipCount = table.Column<int>(type: "integer", nullable: false),
                    ErrorSummary = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DiscoveryRuns", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "JobAiAnalyses",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    JobId = table.Column<Guid>(type: "uuid", nullable: false),
                    CandidateProfileId = table.Column<Guid>(type: "uuid", nullable: false),
                    Provider = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Model = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    FitScore = table.Column<int>(type: "integer", nullable: false),
                    Recommendation = table.Column<int>(type: "integer", nullable: false),
                    Summary = table.Column<string>(type: "text", nullable: false),
                    StrongMatches = table.Column<List<string>>(type: "text[]", nullable: false),
                    MissingSkills = table.Column<List<string>>(type: "text[]", nullable: false),
                    Blockers = table.Column<List<string>>(type: "text[]", nullable: false),
                    Risks = table.Column<List<string>>(type: "text[]", nullable: false),
                    SeniorityFit = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    LocationFit = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    SalaryFit = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    Confidence = table.Column<double>(type: "double precision", nullable: false),
                    PromptTokens = table.Column<int>(type: "integer", nullable: true),
                    CompletionTokens = table.Column<int>(type: "integer", nullable: true),
                    TotalTokens = table.Column<int>(type: "integer", nullable: true),
                    EstimatedCost = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: true),
                    DurationMs = table.Column<long>(type: "bigint", nullable: false),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    ErrorMessage = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    RawResponse = table.Column<string>(type: "text", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_JobAiAnalyses", x => x.Id);
                    table.ForeignKey(
                        name: "FK_JobAiAnalyses_CandidateProfiles_CandidateProfileId",
                        column: x => x.CandidateProfileId,
                        principalTable: "CandidateProfiles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_JobAiAnalyses_Jobs_JobId",
                        column: x => x.JobId,
                        principalTable: "Jobs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "DiscoveryProviderRuns",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    DiscoveryRunId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProviderName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Found = table.Column<int>(type: "integer", nullable: false),
                    NewJobs = table.Column<int>(type: "integer", nullable: false),
                    Duplicates = table.Column<int>(type: "integer", nullable: false),
                    Failed = table.Column<bool>(type: "boolean", nullable: false),
                    ErrorMessage = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    StartedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CompletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DiscoveryProviderRuns", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DiscoveryProviderRuns_DiscoveryRuns_DiscoveryRunId",
                        column: x => x.DiscoveryRunId,
                        principalTable: "DiscoveryRuns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_JobMatches_AiFitScore",
                table: "JobMatches",
                column: "AiFitScore");

            migrationBuilder.CreateIndex(
                name: "IX_JobMatches_DeterministicScore",
                table: "JobMatches",
                column: "DeterministicScore");

            migrationBuilder.CreateIndex(
                name: "IX_JobMatches_IsManualOverride",
                table: "JobMatches",
                column: "IsManualOverride");

            migrationBuilder.CreateIndex(
                name: "IX_AiUsageRecords_JobId",
                table: "AiUsageRecords",
                column: "JobId");

            migrationBuilder.CreateIndex(
                name: "IX_AiUsageRecords_RequestedAt",
                table: "AiUsageRecords",
                column: "RequestedAt");

            migrationBuilder.CreateIndex(
                name: "IX_AiUsageRecords_Success",
                table: "AiUsageRecords",
                column: "Success");

            migrationBuilder.CreateIndex(
                name: "IX_ApplicationAnswers_Category",
                table: "ApplicationAnswers",
                column: "Category");

            migrationBuilder.CreateIndex(
                name: "IX_ApplicationAnswers_IsVerified",
                table: "ApplicationAnswers",
                column: "IsVerified");

            migrationBuilder.CreateIndex(
                name: "IX_ApplicationAnswers_NormalizedQuestion",
                table: "ApplicationAnswers",
                column: "NormalizedQuestion");

            migrationBuilder.CreateIndex(
                name: "IX_DiscoveryProviderRuns_DiscoveryRunId",
                table: "DiscoveryProviderRuns",
                column: "DiscoveryRunId");

            migrationBuilder.CreateIndex(
                name: "IX_DiscoveryProviderRuns_ProviderName",
                table: "DiscoveryProviderRuns",
                column: "ProviderName");

            migrationBuilder.CreateIndex(
                name: "IX_DiscoveryRuns_StartedAt",
                table: "DiscoveryRuns",
                column: "StartedAt");

            migrationBuilder.CreateIndex(
                name: "IX_DiscoveryRuns_Status",
                table: "DiscoveryRuns",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_DiscoveryRuns_TriggeredBy",
                table: "DiscoveryRuns",
                column: "TriggeredBy");

            migrationBuilder.CreateIndex(
                name: "IX_JobAiAnalyses_CandidateProfileId",
                table: "JobAiAnalyses",
                column: "CandidateProfileId");

            migrationBuilder.CreateIndex(
                name: "IX_JobAiAnalyses_CreatedAt",
                table: "JobAiAnalyses",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_JobAiAnalyses_JobId_CandidateProfileId_CreatedAt",
                table: "JobAiAnalyses",
                columns: new[] { "JobId", "CandidateProfileId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_JobAiAnalyses_Status",
                table: "JobAiAnalyses",
                column: "Status");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AiUsageRecords");

            migrationBuilder.DropTable(
                name: "ApplicationAnswers");

            migrationBuilder.DropTable(
                name: "DiscoveryProviderRuns");

            migrationBuilder.DropTable(
                name: "JobAiAnalyses");

            migrationBuilder.DropTable(
                name: "DiscoveryRuns");

            migrationBuilder.DropIndex(
                name: "IX_JobMatches_AiFitScore",
                table: "JobMatches");

            migrationBuilder.DropIndex(
                name: "IX_JobMatches_DeterministicScore",
                table: "JobMatches");

            migrationBuilder.DropIndex(
                name: "IX_JobMatches_IsManualOverride",
                table: "JobMatches");

            migrationBuilder.DropColumn(
                name: "AiConfidence",
                table: "JobMatches");

            migrationBuilder.DropColumn(
                name: "AiFitScore",
                table: "JobMatches");

            migrationBuilder.DropColumn(
                name: "DeterministicScore",
                table: "JobMatches");

            migrationBuilder.DropColumn(
                name: "IsManualOverride",
                table: "JobMatches");

            migrationBuilder.DropColumn(
                name: "LatestAiAnalysisId",
                table: "JobMatches");

            migrationBuilder.DropColumn(
                name: "UpdatedAt",
                table: "JobMatches");
        }
    }
}
