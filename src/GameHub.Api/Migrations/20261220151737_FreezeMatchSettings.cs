using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GameHub.Api.Migrations
{
    /// <inheritdoc />
    public partial class FreezeMatchSettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_MatchConfigurations_GameConfigurations_GameConfigurationId",
                table: "MatchConfigurations");

            migrationBuilder.AddColumn<string>(
                name: "GameModule",
                table: "Matches",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "GameVersion",
                table: "Matches",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<TimeSpan>(
                name: "MaxDuration",
                table: "Matches",
                type: "interval",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "MaxPlayers",
                table: "Matches",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "MinPlayers",
                table: "Matches",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "ConfigId",
                table: "MatchConfigurations",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "DataType",
                table: "MatchConfigurations",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "DisplayName",
                table: "MatchConfigurations",
                type: "character varying(160)",
                maxLength: 160,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Name",
                table: "MatchConfigurations",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "OptionDisplayName",
                table: "MatchConfigurations",
                type: "character varying(160)",
                maxLength: 160,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "OptionName",
                table: "MatchConfigurations",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Order",
                table: "MatchConfigurations",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            // Antes de esta migración solo se conservaban los valores enviados por el creador.
            migrationBuilder.Sql("""
                UPDATE "Matches" AS m
                SET "GameModule" = g."GameModule", "GameVersion" = g."Version",
                    "MinPlayers" = g."MinPlayers", "MaxPlayers" = g."MaxPlayers",
                    "MaxDuration" = g."MaxDuration"
                FROM "Games" AS g
                WHERE g."Id" = m."GameId";

                UPDATE "MatchConfigurations" AS mc
                SET "ConfigId" = c."Id", "Name" = c."Name", "DisplayName" = c."DisplayName",
                    "DataType" = c."DataType", "Order" = c."Order"
                FROM "GameConfigurations" AS gc
                JOIN "Configurations" AS c ON c."Id" = gc."ConfigId"
                WHERE gc."Id" = mc."GameConfigurationId";

                UPDATE "MatchConfigurations" AS mc
                SET "OptionName" = o."Name", "OptionDisplayName" = o."DisplayName"
                FROM "ConfigurationOptions" AS o
                WHERE mc."DataType" = 'Select' AND o."ConfigId" = mc."ConfigId"
                    AND o."Id"::text = mc."Value";

                ALTER TABLE "Matches"
                    ALTER COLUMN "GameModule" DROP DEFAULT,
                    ALTER COLUMN "GameVersion" DROP DEFAULT,
                    ALTER COLUMN "MinPlayers" DROP DEFAULT;

                ALTER TABLE "MatchConfigurations"
                    ALTER COLUMN "ConfigId" DROP DEFAULT,
                    ALTER COLUMN "Name" DROP DEFAULT,
                    ALTER COLUMN "DisplayName" DROP DEFAULT,
                    ALTER COLUMN "DataType" DROP DEFAULT,
                    ALTER COLUMN "Order" DROP DEFAULT;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "GameModule",
                table: "Matches");

            migrationBuilder.DropColumn(
                name: "GameVersion",
                table: "Matches");

            migrationBuilder.DropColumn(
                name: "MaxDuration",
                table: "Matches");

            migrationBuilder.DropColumn(
                name: "MaxPlayers",
                table: "Matches");

            migrationBuilder.DropColumn(
                name: "MinPlayers",
                table: "Matches");

            migrationBuilder.DropColumn(
                name: "ConfigId",
                table: "MatchConfigurations");

            migrationBuilder.DropColumn(
                name: "DataType",
                table: "MatchConfigurations");

            migrationBuilder.DropColumn(
                name: "DisplayName",
                table: "MatchConfigurations");

            migrationBuilder.DropColumn(
                name: "Name",
                table: "MatchConfigurations");

            migrationBuilder.DropColumn(
                name: "OptionDisplayName",
                table: "MatchConfigurations");

            migrationBuilder.DropColumn(
                name: "OptionName",
                table: "MatchConfigurations");

            migrationBuilder.DropColumn(
                name: "Order",
                table: "MatchConfigurations");

            migrationBuilder.AddForeignKey(
                name: "FK_MatchConfigurations_GameConfigurations_GameConfigurationId",
                table: "MatchConfigurations",
                column: "GameConfigurationId",
                principalTable: "GameConfigurations",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
