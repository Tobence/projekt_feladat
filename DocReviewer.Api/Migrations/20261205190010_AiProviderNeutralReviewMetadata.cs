using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DocReviewer.Api.Migrations;

/// <inheritdoc />
public partial class _20261205190010_AiProviderNeutralReviewMetadata : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.RenameColumn(
            name: "PerplexityResponseId",
            table: "DocumentReviews",
            newName: "AiResponseId");

        migrationBuilder.AddColumn<int>(
            name: "ComplianceScore",
            table: "DocumentReviews",
            type: "INTEGER",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<string>(
            name: "AiProviderUsed",
            table: "AuditLogs",
            type: "TEXT",
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "ComplianceScore",
            table: "DocumentReviews");

        migrationBuilder.DropColumn(
            name: "AiProviderUsed",
            table: "AuditLogs");

        migrationBuilder.RenameColumn(
            name: "AiResponseId",
            table: "DocumentReviews",
            newName: "PerplexityResponseId");
    }
}
