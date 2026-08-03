using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JobAgent.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Phase4_IntelligenceQueueAnalytics : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<double>(
                name: "EstimatedInterviewProbability",
                table: "Applications",
                type: "double precision",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Outcome",
                table: "Applications",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "RoleCategory",
                table: "Applications",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "SelectedCoverLetterId",
                table: "Applications",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "SelectedCvVersionId",
                table: "Applications",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "OperationType",
                table: "AiUsageRecords",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "ApplicationEvents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ApplicationId = table.Column<Guid>(type: "uuid", nullable: false),
                    EventType = table.Column<int>(type: "integer", nullable: false),
                    OccurredAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Source = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Notes = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ApplicationEvents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ApplicationEvents_Applications_ApplicationId",
                        column: x => x.ApplicationId,
                        principalTable: "Applications",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ApplicationQueueItems",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ApplicationId = table.Column<Guid>(type: "uuid", nullable: false),
                    Priority = table.Column<int>(type: "integer", nullable: false),
                    PriorityScore = table.Column<double>(type: "double precision", nullable: false),
                    PriorityReason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    QueuedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    StartedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CompletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    AttemptCount = table.Column<int>(type: "integer", nullable: false),
                    NextAttemptAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    LastError = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ApplicationQueueItems", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ApplicationQueueItems_Applications_ApplicationId",
                        column: x => x.ApplicationId,
                        principalTable: "Applications",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "CandidateFacts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CandidateProfileId = table.Column<Guid>(type: "uuid", nullable: false),
                    SourceCvId = table.Column<Guid>(type: "uuid", nullable: true),
                    Section = table.Column<int>(type: "integer", nullable: false),
                    Label = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    Value = table.Column<string>(type: "text", nullable: false),
                    Provenance = table.Column<int>(type: "integer", nullable: false),
                    Verification = table.Column<int>(type: "integer", nullable: false),
                    Notes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CandidateFacts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CandidateFacts_CandidateProfiles_CandidateProfileId",
                        column: x => x.CandidateProfileId,
                        principalTable: "CandidateProfiles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "CoverLetterVersions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CandidateProfileId = table.Column<Guid>(type: "uuid", nullable: false),
                    JobId = table.Column<Guid>(type: "uuid", nullable: false),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    Content = table.Column<string>(type: "text", nullable: false),
                    Provider = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    Model = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    PromptTokens = table.Column<int>(type: "integer", nullable: true),
                    CompletionTokens = table.Column<int>(type: "integer", nullable: true),
                    EstimatedCost = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: true),
                    ValidationIssuesJson = table.Column<string>(type: "text", nullable: true),
                    ContentHash = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    IsImmutable = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ApprovedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    RejectedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CoverLetterVersions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CoverLetterVersions_CandidateProfiles_CandidateProfileId",
                        column: x => x.CandidateProfileId,
                        principalTable: "CandidateProfiles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_CoverLetterVersions_Jobs_JobId",
                        column: x => x.JobId,
                        principalTable: "Jobs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "CvVersions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CandidateProfileId = table.Column<Guid>(type: "uuid", nullable: false),
                    SourceCvId = table.Column<Guid>(type: "uuid", nullable: false),
                    JobId = table.Column<Guid>(type: "uuid", nullable: true),
                    VersionType = table.Column<int>(type: "integer", nullable: false),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    FileName = table.Column<string>(type: "character varying(260)", maxLength: 260, nullable: false),
                    StorageKey = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    ContentType = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    FileSizeBytes = table.Column<long>(type: "bigint", nullable: false),
                    GeneratedBy = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    Model = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    ContentHash = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    StructuredContentJson = table.Column<string>(type: "text", nullable: true),
                    ChangeSummaryJson = table.Column<string>(type: "text", nullable: true),
                    ValidationIssuesJson = table.Column<string>(type: "text", nullable: true),
                    Notes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    IsImmutable = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ApprovedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    RejectedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CvVersions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CvVersions_CVs_SourceCvId",
                        column: x => x.SourceCvId,
                        principalTable: "CVs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CvVersions_CandidateProfiles_CandidateProfileId",
                        column: x => x.CandidateProfileId,
                        principalTable: "CandidateProfiles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_CvVersions_Jobs_JobId",
                        column: x => x.JobId,
                        principalTable: "Jobs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Applications_Outcome",
                table: "Applications",
                column: "Outcome");

            migrationBuilder.CreateIndex(
                name: "IX_Applications_RoleCategory",
                table: "Applications",
                column: "RoleCategory");

            migrationBuilder.CreateIndex(
                name: "IX_Applications_SelectedCoverLetterId",
                table: "Applications",
                column: "SelectedCoverLetterId");

            migrationBuilder.CreateIndex(
                name: "IX_Applications_SelectedCvVersionId",
                table: "Applications",
                column: "SelectedCvVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_AiUsageRecords_OperationType",
                table: "AiUsageRecords",
                column: "OperationType");

            migrationBuilder.CreateIndex(
                name: "IX_ApplicationEvents_ApplicationId",
                table: "ApplicationEvents",
                column: "ApplicationId");

            migrationBuilder.CreateIndex(
                name: "IX_ApplicationEvents_EventType",
                table: "ApplicationEvents",
                column: "EventType");

            migrationBuilder.CreateIndex(
                name: "IX_ApplicationEvents_OccurredAt",
                table: "ApplicationEvents",
                column: "OccurredAt");

            migrationBuilder.CreateIndex(
                name: "IX_ApplicationQueueItems_ApplicationId",
                table: "ApplicationQueueItems",
                column: "ApplicationId");

            migrationBuilder.CreateIndex(
                name: "IX_ApplicationQueueItems_PriorityScore",
                table: "ApplicationQueueItems",
                column: "PriorityScore");

            migrationBuilder.CreateIndex(
                name: "IX_ApplicationQueueItems_Status",
                table: "ApplicationQueueItems",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_CandidateFacts_CandidateProfileId",
                table: "CandidateFacts",
                column: "CandidateProfileId");

            migrationBuilder.CreateIndex(
                name: "IX_CandidateFacts_Section",
                table: "CandidateFacts",
                column: "Section");

            migrationBuilder.CreateIndex(
                name: "IX_CandidateFacts_Verification",
                table: "CandidateFacts",
                column: "Verification");

            migrationBuilder.CreateIndex(
                name: "IX_CoverLetterVersions_CandidateProfileId",
                table: "CoverLetterVersions",
                column: "CandidateProfileId");

            migrationBuilder.CreateIndex(
                name: "IX_CoverLetterVersions_JobId_Status",
                table: "CoverLetterVersions",
                columns: new[] { "JobId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_CvVersions_CandidateProfileId",
                table: "CvVersions",
                column: "CandidateProfileId");

            migrationBuilder.CreateIndex(
                name: "IX_CvVersions_JobId_SourceCvId_ContentHash",
                table: "CvVersions",
                columns: new[] { "JobId", "SourceCvId", "ContentHash" });

            migrationBuilder.CreateIndex(
                name: "IX_CvVersions_SourceCvId",
                table: "CvVersions",
                column: "SourceCvId");

            migrationBuilder.CreateIndex(
                name: "IX_CvVersions_Status",
                table: "CvVersions",
                column: "Status");

            migrationBuilder.AddForeignKey(
                name: "FK_Applications_CoverLetterVersions_SelectedCoverLetterId",
                table: "Applications",
                column: "SelectedCoverLetterId",
                principalTable: "CoverLetterVersions",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_Applications_CvVersions_SelectedCvVersionId",
                table: "Applications",
                column: "SelectedCvVersionId",
                principalTable: "CvVersions",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Applications_CoverLetterVersions_SelectedCoverLetterId",
                table: "Applications");

            migrationBuilder.DropForeignKey(
                name: "FK_Applications_CvVersions_SelectedCvVersionId",
                table: "Applications");

            migrationBuilder.DropTable(
                name: "ApplicationEvents");

            migrationBuilder.DropTable(
                name: "ApplicationQueueItems");

            migrationBuilder.DropTable(
                name: "CandidateFacts");

            migrationBuilder.DropTable(
                name: "CoverLetterVersions");

            migrationBuilder.DropTable(
                name: "CvVersions");

            migrationBuilder.DropIndex(
                name: "IX_Applications_Outcome",
                table: "Applications");

            migrationBuilder.DropIndex(
                name: "IX_Applications_RoleCategory",
                table: "Applications");

            migrationBuilder.DropIndex(
                name: "IX_Applications_SelectedCoverLetterId",
                table: "Applications");

            migrationBuilder.DropIndex(
                name: "IX_Applications_SelectedCvVersionId",
                table: "Applications");

            migrationBuilder.DropIndex(
                name: "IX_AiUsageRecords_OperationType",
                table: "AiUsageRecords");

            migrationBuilder.DropColumn(
                name: "EstimatedInterviewProbability",
                table: "Applications");

            migrationBuilder.DropColumn(
                name: "Outcome",
                table: "Applications");

            migrationBuilder.DropColumn(
                name: "RoleCategory",
                table: "Applications");

            migrationBuilder.DropColumn(
                name: "SelectedCoverLetterId",
                table: "Applications");

            migrationBuilder.DropColumn(
                name: "SelectedCvVersionId",
                table: "Applications");

            migrationBuilder.DropColumn(
                name: "OperationType",
                table: "AiUsageRecords");
        }
    }
}
