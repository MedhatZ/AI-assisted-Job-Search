using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JobAgent.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Phase3_ApplicationAutomation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "AppliedAt",
                table: "Applications",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ExternalConfirmationReference",
                table: "Applications",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FailureCode",
                table: "Applications",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FailureMessage",
                table: "Applications",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FieldSummaryJson",
                table: "Applications",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "LastAutomationRunId",
                table: "Applications",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LastScreenshotStorageKey",
                table: "Applications",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Provider",
                table: "Applications",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ReadyForSubmitAt",
                table: "Applications",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "SelectedCvId",
                table: "Applications",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ApplicationAutomationRuns",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ApplicationId = table.Column<Guid>(type: "uuid", nullable: false),
                    Provider = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    StartedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CompletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    DryRun = table.Column<bool>(type: "boolean", nullable: false),
                    StepsCompleted = table.Column<int>(type: "integer", nullable: false),
                    FailureCode = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    FailureMessage = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    FinalUrl = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    ScreenshotStorageKey = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ApplicationAutomationRuns", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ApplicationAutomationRuns_Applications_ApplicationId",
                        column: x => x.ApplicationId,
                        principalTable: "Applications",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ApplicationReviewItems",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ApplicationId = table.Column<Guid>(type: "uuid", nullable: false),
                    JobId = table.Column<Guid>(type: "uuid", nullable: false),
                    QuestionText = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    NormalizedQuestion = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    FieldType = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    SuggestedAnswer = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    MatchConfidence = table.Column<double>(type: "double precision", nullable: true),
                    Reason = table.Column<int>(type: "integer", nullable: false),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    ResolvedAnswer = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    ScreenshotStorageKey = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    AutomationRunId = table.Column<Guid>(type: "uuid", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ResolvedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ApplicationReviewItems", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ApplicationReviewItems_Applications_ApplicationId",
                        column: x => x.ApplicationId,
                        principalTable: "Applications",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ApplicationReviewItems_Jobs_JobId",
                        column: x => x.JobId,
                        principalTable: "Jobs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ApplicationAutomationSteps",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    RunId = table.Column<Guid>(type: "uuid", nullable: false),
                    Order = table.Column<int>(type: "integer", nullable: false),
                    Action = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    FieldName = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    Result = table.Column<int>(type: "integer", nullable: false),
                    Message = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    DurationMs = table.Column<long>(type: "bigint", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ApplicationAutomationSteps", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ApplicationAutomationSteps_ApplicationAutomationRuns_RunId",
                        column: x => x.RunId,
                        principalTable: "ApplicationAutomationRuns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Applications_SelectedCvId",
                table: "Applications",
                column: "SelectedCvId");

            migrationBuilder.CreateIndex(
                name: "IX_ApplicationAutomationRuns_ApplicationId",
                table: "ApplicationAutomationRuns",
                column: "ApplicationId");

            migrationBuilder.CreateIndex(
                name: "IX_ApplicationAutomationRuns_StartedAt",
                table: "ApplicationAutomationRuns",
                column: "StartedAt");

            migrationBuilder.CreateIndex(
                name: "IX_ApplicationAutomationRuns_Status",
                table: "ApplicationAutomationRuns",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_ApplicationAutomationSteps_RunId",
                table: "ApplicationAutomationSteps",
                column: "RunId");

            migrationBuilder.CreateIndex(
                name: "IX_ApplicationReviewItems_ApplicationId",
                table: "ApplicationReviewItems",
                column: "ApplicationId");

            migrationBuilder.CreateIndex(
                name: "IX_ApplicationReviewItems_CreatedAt",
                table: "ApplicationReviewItems",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_ApplicationReviewItems_JobId",
                table: "ApplicationReviewItems",
                column: "JobId");

            migrationBuilder.CreateIndex(
                name: "IX_ApplicationReviewItems_Status",
                table: "ApplicationReviewItems",
                column: "Status");

            migrationBuilder.AddForeignKey(
                name: "FK_Applications_CVs_SelectedCvId",
                table: "Applications",
                column: "SelectedCvId",
                principalTable: "CVs",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Applications_CVs_SelectedCvId",
                table: "Applications");

            migrationBuilder.DropTable(
                name: "ApplicationAutomationSteps");

            migrationBuilder.DropTable(
                name: "ApplicationReviewItems");

            migrationBuilder.DropTable(
                name: "ApplicationAutomationRuns");

            migrationBuilder.DropIndex(
                name: "IX_Applications_SelectedCvId",
                table: "Applications");

            migrationBuilder.DropColumn(
                name: "AppliedAt",
                table: "Applications");

            migrationBuilder.DropColumn(
                name: "ExternalConfirmationReference",
                table: "Applications");

            migrationBuilder.DropColumn(
                name: "FailureCode",
                table: "Applications");

            migrationBuilder.DropColumn(
                name: "FailureMessage",
                table: "Applications");

            migrationBuilder.DropColumn(
                name: "FieldSummaryJson",
                table: "Applications");

            migrationBuilder.DropColumn(
                name: "LastAutomationRunId",
                table: "Applications");

            migrationBuilder.DropColumn(
                name: "LastScreenshotStorageKey",
                table: "Applications");

            migrationBuilder.DropColumn(
                name: "Provider",
                table: "Applications");

            migrationBuilder.DropColumn(
                name: "ReadyForSubmitAt",
                table: "Applications");

            migrationBuilder.DropColumn(
                name: "SelectedCvId",
                table: "Applications");
        }
    }
}
