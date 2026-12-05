using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DocReviewer.Api.Migrations;

/// <inheritdoc />
public partial class _20261205172429_PersistReviewAnalysisLists : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "MissingItemsJson",
            table: "DocumentReviews",
            type: "TEXT",
            nullable: false,
            defaultValue: "[]");

        migrationBuilder.AddColumn<string>(
            name: "QuestionsJson",
            table: "DocumentReviews",
            type: "TEXT",
            nullable: false,
            defaultValue: "[]");

        migrationBuilder.AddColumn<string>(
            name: "RecommendedActionsJson",
            table: "DocumentReviews",
            type: "TEXT",
            nullable: false,
            defaultValue: "[]");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "MissingItemsJson",
            table: "DocumentReviews");

        migrationBuilder.DropColumn(
            name: "QuestionsJson",
            table: "DocumentReviews");

        migrationBuilder.DropColumn(
            name: "RecommendedActionsJson",
            table: "DocumentReviews");
    }
}
