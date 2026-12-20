using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GameHub.Api.Migrations
{
    /// <inheritdoc />
    public partial class ParticipantAbandonment : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "AbandonedAt",
                table: "Participants",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.Sql("""
                UPDATE "Participants" AS participant
                SET "AbandonedAt" = game."EndedAt"
                FROM "Matches" AS game
                WHERE participant."MatchId" = game."Id"
                  AND participant."UserId" = game."AbandonedByUserId";
                """);

            migrationBuilder.DropForeignKey(
                name: "FK_Matches_Users_AbandonedByUserId",
                table: "Matches");

            migrationBuilder.DropIndex(
                name: "IX_Matches_AbandonedByUserId",
                table: "Matches");

            migrationBuilder.DropColumn(
                name: "AbandonedByUserId",
                table: "Matches");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "AbandonedByUserId",
                table: "Matches",
                type: "integer",
                nullable: true);

            // El esquema anterior solo permite conservar el último abandono.
            migrationBuilder.Sql("""
                UPDATE "Matches" AS game
                SET "AbandonedByUserId" = (
                    SELECT participant."UserId"
                    FROM "Participants" AS participant
                    WHERE participant."MatchId" = game."Id" AND participant."AbandonedAt" IS NOT NULL
                    ORDER BY participant."AbandonedAt" DESC, participant."Id" DESC
                    LIMIT 1
                )
                WHERE game."EndReason" = 2;
                """);

            migrationBuilder.DropColumn(
                name: "AbandonedAt",
                table: "Participants");

            migrationBuilder.CreateIndex(
                name: "IX_Matches_AbandonedByUserId",
                table: "Matches",
                column: "AbandonedByUserId");

            migrationBuilder.AddForeignKey(
                name: "FK_Matches_Users_AbandonedByUserId",
                table: "Matches",
                column: "AbandonedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
