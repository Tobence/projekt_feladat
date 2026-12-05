using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DocReviewer.Api.Migrations;

/// <inheritdoc />
public partial class _20261205204344_PersistGapExpertReview : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "ExpertComment",
            table: "GapItems",
            type: "TEXT",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "ExpertDecision",
            table: "GapItems",
            type: "TEXT",
            nullable: false,
            defaultValue: "Pending");

        migrationBuilder.AddColumn<DateTime>(
            name: "ReviewedAtUtc",
            table: "GapItems",
            type: "TEXT",
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "ExpertComment",
            table: "GapItems");

        migrationBuilder.DropColumn(
            name: "ExpertDecision",
            table: "GapItems");

        migrationBuilder.DropColumn(
            name: "ReviewedAtUtc",
            table: "GapItems");
    }
}
