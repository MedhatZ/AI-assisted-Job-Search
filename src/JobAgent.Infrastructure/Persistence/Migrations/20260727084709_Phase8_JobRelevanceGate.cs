using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JobAgent.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Phase8_JobRelevanceGate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Relevance",
                table: "JobMatches",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "RelevanceReason",
                table: "JobMatches",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_JobMatches_Relevance",
                table: "JobMatches",
                column: "Relevance");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_JobMatches_Relevance",
                table: "JobMatches");

            migrationBuilder.DropColumn(
                name: "Relevance",
                table: "JobMatches");

            migrationBuilder.DropColumn(
                name: "RelevanceReason",
                table: "JobMatches");
        }
    }
}
