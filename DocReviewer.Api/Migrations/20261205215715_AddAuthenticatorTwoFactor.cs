using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DocReviewer.Api.Migrations;

/// <inheritdoc />
public partial class _20261205215715_AddAuthenticatorTwoFactor : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "AuthenticatorChallengeAttempts",
            table: "Users",
            type: "INTEGER",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<DateTime>(
            name: "AuthenticatorChallengeExpiresAtUtc",
            table: "Users",
            type: "TEXT",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "AuthenticatorChallengeTokenHash",
            table: "Users",
            type: "TEXT",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "AuthenticatorEnrollmentAttempts",
            table: "Users",
            type: "INTEGER",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<DateTime>(
            name: "AuthenticatorEnrollmentExpiresAtUtc",
            table: "Users",
            type: "TEXT",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "AuthenticatorEnrollmentTokenHash",
            table: "Users",
            type: "TEXT",
            nullable: true);

        migrationBuilder.AddColumn<long>(
            name: "AuthenticatorLastAcceptedTimeStep",
            table: "Users",
            type: "INTEGER",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "AuthenticatorSecretProtected",
            table: "Users",
            type: "TEXT",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "PendingAuthenticatorSecretProtected",
            table: "Users",
            type: "TEXT",
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "AuthenticatorChallengeAttempts",
            table: "Users");

        migrationBuilder.DropColumn(
            name: "AuthenticatorChallengeExpiresAtUtc",
            table: "Users");

        migrationBuilder.DropColumn(
            name: "AuthenticatorChallengeTokenHash",
            table: "Users");

        migrationBuilder.DropColumn(
            name: "AuthenticatorEnrollmentAttempts",
            table: "Users");

        migrationBuilder.DropColumn(
            name: "AuthenticatorEnrollmentExpiresAtUtc",
            table: "Users");

        migrationBuilder.DropColumn(
            name: "AuthenticatorEnrollmentTokenHash",
            table: "Users");

        migrationBuilder.DropColumn(
            name: "AuthenticatorLastAcceptedTimeStep",
            table: "Users");

        migrationBuilder.DropColumn(
            name: "AuthenticatorSecretProtected",
            table: "Users");

        migrationBuilder.DropColumn(
            name: "PendingAuthenticatorSecretProtected",
            table: "Users");
    }
}
