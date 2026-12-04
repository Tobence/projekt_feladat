using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DocReviewer.Api.Migrations;

/// <inheritdoc />
public partial class _20261204210357_AddStructuredNis2ReviewAndGapPlan : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "Claim",
            table: "ReviewFindings",
            type: "TEXT",
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<double>(
            name: "ConfidenceScore",
            table: "ReviewFindings",
            type: "REAL",
            nullable: false,
            defaultValue: 0.0);

        migrationBuilder.AddColumn<string>(
            name: "DocumentSourceRef",
            table: "ReviewFindings",
            type: "TEXT",
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<bool>(
            name: "ExpertCheckRequired",
            table: "ReviewFindings",
            type: "INTEGER",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<string>(
            name: "ExpertComment",
            table: "ReviewFindings",
            type: "TEXT",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "ExpertDecision",
            table: "ReviewFindings",
            type: "TEXT",
            nullable: false,
            defaultValue: "Pending");

        migrationBuilder.AddColumn<bool>(
            name: "IsLegalRequirement",
            table: "ReviewFindings",
            type: "INTEGER",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<Guid>(
            name: "Nis2RequirementId",
            table: "ReviewFindings",
            type: "TEXT",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "Reasoning",
            table: "ReviewFindings",
            type: "TEXT",
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<DateTime>(
            name: "ReviewedAt",
            table: "ReviewFindings",
            type: "TEXT",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "UncertaintyNote",
            table: "ReviewFindings",
            type: "TEXT",
            nullable: false,
            defaultValue: "");

        migrationBuilder.CreateTable(
            name: "AuditLogs",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                Timestamp = table.Column<DateTime>(type: "TEXT", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                Username = table.Column<string>(type: "TEXT", nullable: false),
                ActionType = table.Column<string>(type: "TEXT", nullable: false),
                EntityName = table.Column<string>(type: "TEXT", nullable: false),
                EntityId = table.Column<string>(type: "TEXT", nullable: false),
                DetailsJson = table.Column<string>(type: "TEXT", nullable: true),
                AiModelUsed = table.Column<string>(type: "TEXT", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AuditLogs", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Nis2Requirements",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                Code = table.Column<string>(type: "TEXT", nullable: false),
                LawReference = table.Column<string>(type: "TEXT", nullable: false),
                Category = table.Column<string>(type: "TEXT", nullable: false),
                Title = table.Column<string>(type: "TEXT", nullable: false),
                Description = table.Column<string>(type: "TEXT", nullable: false),
                ExpectedControl = table.Column<string>(type: "TEXT", nullable: false),
                RequiredEvidence = table.Column<string>(type: "TEXT", nullable: false),
                AuditQuestion = table.Column<string>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Nis2Requirements", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "GapItems",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                ReviewId = table.Column<Guid>(type: "TEXT", nullable: false),
                FindingId = table.Column<Guid>(type: "TEXT", nullable: true),
                Nis2RequirementId = table.Column<Guid>(type: "TEXT", nullable: false),
                GapDescription = table.Column<string>(type: "TEXT", nullable: false),
                MissingEvidence = table.Column<string>(type: "TEXT", nullable: false),
                AiSuggestedSeverity = table.Column<string>(type: "TEXT", nullable: false),
                FinalExpertSeverity = table.Column<string>(type: "TEXT", nullable: true),
                SuggestedAction = table.Column<string>(type: "TEXT", nullable: false),
                ResponsibleRole = table.Column<string>(type: "TEXT", nullable: false),
                TargetDays = table.Column<int>(type: "INTEGER", nullable: false),
                AiPriorityReason = table.Column<string>(type: "TEXT", nullable: false),
                IsDraft = table.Column<bool>(type: "INTEGER", nullable: false, defaultValue: true),
                ExpertApproved = table.Column<bool>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_GapItems", x => x.Id);
                table.ForeignKey(
                    name: "FK_GapItems_DocumentReviews_ReviewId",
                    column: x => x.ReviewId,
                    principalTable: "DocumentReviews",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_GapItems_Nis2Requirements_Nis2RequirementId",
                    column: x => x.Nis2RequirementId,
                    principalTable: "Nis2Requirements",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_GapItems_ReviewFindings_FindingId",
                    column: x => x.FindingId,
                    principalTable: "ReviewFindings",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
            });

        migrationBuilder.CreateIndex(
            name: "IX_ReviewFindings_Nis2RequirementId",
            table: "ReviewFindings",
            column: "Nis2RequirementId");

        migrationBuilder.CreateIndex(
            name: "IX_AuditLogs_Timestamp",
            table: "AuditLogs",
            column: "Timestamp");

        migrationBuilder.CreateIndex(
            name: "IX_GapItems_FindingId",
            table: "GapItems",
            column: "FindingId");

        migrationBuilder.CreateIndex(
            name: "IX_GapItems_Nis2RequirementId",
            table: "GapItems",
            column: "Nis2RequirementId");

        migrationBuilder.CreateIndex(
            name: "IX_GapItems_ReviewId",
            table: "GapItems",
            column: "ReviewId");

        migrationBuilder.CreateIndex(
            name: "IX_Nis2Requirements_Code",
            table: "Nis2Requirements",
            column: "Code",
            unique: true);

        migrationBuilder.AddForeignKey(
            name: "FK_ReviewFindings_Nis2Requirements_Nis2RequirementId",
            table: "ReviewFindings",
            column: "Nis2RequirementId",
            principalTable: "Nis2Requirements",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_ReviewFindings_Nis2Requirements_Nis2RequirementId",
            table: "ReviewFindings");

        migrationBuilder.DropTable(
            name: "AuditLogs");

        migrationBuilder.DropTable(
            name: "GapItems");

        migrationBuilder.DropTable(
            name: "Nis2Requirements");

        migrationBuilder.DropIndex(
            name: "IX_ReviewFindings_Nis2RequirementId",
            table: "ReviewFindings");

        migrationBuilder.DropColumn(
            name: "Claim",
            table: "ReviewFindings");

        migrationBuilder.DropColumn(
            name: "ConfidenceScore",
            table: "ReviewFindings");

        migrationBuilder.DropColumn(
            name: "DocumentSourceRef",
            table: "ReviewFindings");

        migrationBuilder.DropColumn(
            name: "ExpertCheckRequired",
            table: "ReviewFindings");

        migrationBuilder.DropColumn(
            name: "ExpertComment",
            table: "ReviewFindings");

        migrationBuilder.DropColumn(
            name: "ExpertDecision",
            table: "ReviewFindings");

        migrationBuilder.DropColumn(
            name: "IsLegalRequirement",
            table: "ReviewFindings");

        migrationBuilder.DropColumn(
            name: "Nis2RequirementId",
            table: "ReviewFindings");

        migrationBuilder.DropColumn(
            name: "Reasoning",
            table: "ReviewFindings");

        migrationBuilder.DropColumn(
            name: "ReviewedAt",
            table: "ReviewFindings");

        migrationBuilder.DropColumn(
            name: "UncertaintyNote",
            table: "ReviewFindings");
    }
}
