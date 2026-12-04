using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DocReviewer.Api.Migrations;

/// <inheritdoc />
public partial class _20261204151607_InitialNis2Review : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Nis2Controls",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                Code = table.Column<string>(type: "TEXT", nullable: false),
                Title = table.Column<string>(type: "TEXT", nullable: false),
                Description = table.Column<string>(type: "TEXT", nullable: false),
                ArticleReference = table.Column<string>(type: "TEXT", nullable: false),
                IsActive = table.Column<bool>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Nis2Controls", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Users",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                Email = table.Column<string>(type: "TEXT", nullable: false),
                PasswordHash = table.Column<string>(type: "TEXT", nullable: false),
                Role = table.Column<string>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Users", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Documents",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                OwnerId = table.Column<Guid>(type: "TEXT", nullable: false),
                FileName = table.Column<string>(type: "TEXT", nullable: false),
                ContentType = table.Column<string>(type: "TEXT", nullable: false),
                SizeBytes = table.Column<long>(type: "INTEGER", nullable: false),
                StoragePath = table.Column<string>(type: "TEXT", nullable: false),
                Sha256Hash = table.Column<string>(type: "TEXT", nullable: false),
                UploadedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Documents", x => x.Id);
                table.ForeignKey(
                    name: "FK_Documents_Users_OwnerId",
                    column: x => x.OwnerId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "DocumentReviews",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                DocumentId = table.Column<Guid>(type: "TEXT", nullable: false),
                OwnerId = table.Column<Guid>(type: "TEXT", nullable: false),
                Rules = table.Column<string>(type: "TEXT", nullable: false),
                EntityType = table.Column<string>(type: "TEXT", nullable: false),
                Sector = table.Column<string>(type: "TEXT", nullable: false),
                Status = table.Column<string>(type: "TEXT", nullable: false),
                Summary = table.Column<string>(type: "TEXT", nullable: false),
                OverallMaturity = table.Column<string>(type: "TEXT", nullable: false),
                OverallRiskLevel = table.Column<string>(type: "TEXT", nullable: false),
                PerplexityResponseId = table.Column<string>(type: "TEXT", nullable: true),
                CreatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_DocumentReviews", x => x.Id);
                table.ForeignKey(
                    name: "FK_DocumentReviews_Documents_DocumentId",
                    column: x => x.DocumentId,
                    principalTable: "Documents",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "Nis2ControlAssessments",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                DocumentReviewId = table.Column<Guid>(type: "TEXT", nullable: false),
                ControlCode = table.Column<string>(type: "TEXT", nullable: false),
                ControlTitle = table.Column<string>(type: "TEXT", nullable: false),
                Status = table.Column<string>(type: "TEXT", nullable: false),
                Confidence = table.Column<string>(type: "TEXT", nullable: false),
                Evidence = table.Column<string>(type: "TEXT", nullable: false),
                Gap = table.Column<string>(type: "TEXT", nullable: false),
                Recommendation = table.Column<string>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Nis2ControlAssessments", x => x.Id);
                table.ForeignKey(
                    name: "FK_Nis2ControlAssessments_DocumentReviews_DocumentReviewId",
                    column: x => x.DocumentReviewId,
                    principalTable: "DocumentReviews",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "ReviewFindings",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                DocumentReviewId = table.Column<Guid>(type: "TEXT", nullable: false),
                Title = table.Column<string>(type: "TEXT", nullable: false),
                Severity = table.Column<string>(type: "TEXT", nullable: false),
                Category = table.Column<string>(type: "TEXT", nullable: false),
                Explanation = table.Column<string>(type: "TEXT", nullable: false),
                Location = table.Column<string>(type: "TEXT", nullable: true),
                Recommendation = table.Column<string>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ReviewFindings", x => x.Id);
                table.ForeignKey(
                    name: "FK_ReviewFindings_DocumentReviews_DocumentReviewId",
                    column: x => x.DocumentReviewId,
                    principalTable: "DocumentReviews",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_DocumentReviews_DocumentId",
            table: "DocumentReviews",
            column: "DocumentId");

        migrationBuilder.CreateIndex(
            name: "IX_Documents_OwnerId",
            table: "Documents",
            column: "OwnerId");

        migrationBuilder.CreateIndex(
            name: "IX_Nis2ControlAssessments_DocumentReviewId",
            table: "Nis2ControlAssessments",
            column: "DocumentReviewId");

        migrationBuilder.CreateIndex(
            name: "IX_Nis2Controls_Code",
            table: "Nis2Controls",
            column: "Code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ReviewFindings_DocumentReviewId",
            table: "ReviewFindings",
            column: "DocumentReviewId");

        migrationBuilder.CreateIndex(
            name: "IX_Users_Email",
            table: "Users",
            column: "Email",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "Nis2ControlAssessments");

        migrationBuilder.DropTable(
            name: "Nis2Controls");

        migrationBuilder.DropTable(
            name: "ReviewFindings");

        migrationBuilder.DropTable(
            name: "DocumentReviews");

        migrationBuilder.DropTable(
            name: "Documents");

        migrationBuilder.DropTable(
            name: "Users");
    }
}
