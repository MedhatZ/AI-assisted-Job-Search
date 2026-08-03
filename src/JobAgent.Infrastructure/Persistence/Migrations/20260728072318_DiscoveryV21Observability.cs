using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JobAgent.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class DiscoveryV21Observability : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "ApiCalls",
                table: "DiscoveryRuns",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "DotNetEvidence",
                table: "DiscoveryRuns",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "DuplicatesPreRelevance",
                table: "DiscoveryRuns",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "GeoEligible",
                table: "DiscoveryRuns",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "QueriesExecuted",
                table: "DiscoveryRuns",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "RelevantCount",
                table: "DiscoveryRuns",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "AiCandidates",
                table: "DiscoveryProviderRuns",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "ApiCalls",
                table: "DiscoveryProviderRuns",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "DotNetEvidence",
                table: "DiscoveryProviderRuns",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "DuplicatesPreRelevance",
                table: "DiscoveryProviderRuns",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<long>(
                name: "DurationMs",
                table: "DiscoveryProviderRuns",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<int>(
                name: "GeoEligible",
                table: "DiscoveryProviderRuns",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "QueriesExecuted",
                table: "DiscoveryProviderRuns",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "Relevant",
                table: "DiscoveryProviderRuns",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "SourceKind",
                table: "DiscoveryProviderRuns",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateTable(
                name: "DiscoveryQueryRuns",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    DiscoveryRunId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProviderName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Family = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    Term = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    GeoLabel = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    SearchProfileId = table.Column<Guid>(type: "uuid", nullable: true),
                    ProfileName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    Fetched = table.Column<int>(type: "integer", nullable: false),
                    UniqueNew = table.Column<int>(type: "integer", nullable: false),
                    DotNetEvidence = table.Column<int>(type: "integer", nullable: false),
                    GeoEligible = table.Column<int>(type: "integer", nullable: false),
                    Relevant = table.Column<int>(type: "integer", nullable: false),
                    ApiCalls = table.Column<int>(type: "integer", nullable: false),
                    DurationMs = table.Column<long>(type: "bigint", nullable: false),
                    Failed = table.Column<bool>(type: "boolean", nullable: false),
                    ErrorMessage = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    StartedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DiscoveryQueryRuns", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DiscoveryQueryRuns_DiscoveryRuns_DiscoveryRunId",
                        column: x => x.DiscoveryRunId,
                        principalTable: "DiscoveryRuns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_DiscoveryQueryRuns_DiscoveryRunId_ProviderName",
                table: "DiscoveryQueryRuns",
                columns: new[] { "DiscoveryRunId", "ProviderName" });

            migrationBuilder.CreateIndex(
                name: "IX_DiscoveryQueryRuns_Family",
                table: "DiscoveryQueryRuns",
                column: "Family");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DiscoveryQueryRuns");

            migrationBuilder.DropColumn(
                name: "ApiCalls",
                table: "DiscoveryRuns");

            migrationBuilder.DropColumn(
                name: "DotNetEvidence",
                table: "DiscoveryRuns");

            migrationBuilder.DropColumn(
                name: "DuplicatesPreRelevance",
                table: "DiscoveryRuns");

            migrationBuilder.DropColumn(
                name: "GeoEligible",
                table: "DiscoveryRuns");

            migrationBuilder.DropColumn(
                name: "QueriesExecuted",
                table: "DiscoveryRuns");

            migrationBuilder.DropColumn(
                name: "RelevantCount",
                table: "DiscoveryRuns");

            migrationBuilder.DropColumn(
                name: "AiCandidates",
                table: "DiscoveryProviderRuns");

            migrationBuilder.DropColumn(
                name: "ApiCalls",
                table: "DiscoveryProviderRuns");

            migrationBuilder.DropColumn(
                name: "DotNetEvidence",
                table: "DiscoveryProviderRuns");

            migrationBuilder.DropColumn(
                name: "DuplicatesPreRelevance",
                table: "DiscoveryProviderRuns");

            migrationBuilder.DropColumn(
                name: "DurationMs",
                table: "DiscoveryProviderRuns");

            migrationBuilder.DropColumn(
                name: "GeoEligible",
                table: "DiscoveryProviderRuns");

            migrationBuilder.DropColumn(
                name: "QueriesExecuted",
                table: "DiscoveryProviderRuns");

            migrationBuilder.DropColumn(
                name: "Relevant",
                table: "DiscoveryProviderRuns");

            migrationBuilder.DropColumn(
                name: "SourceKind",
                table: "DiscoveryProviderRuns");
        }
    }
}
