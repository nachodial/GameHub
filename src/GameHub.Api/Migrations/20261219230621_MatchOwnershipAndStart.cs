using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GameHub.Api.Migrations
{
    /// <inheritdoc />
    public partial class MatchOwnershipAndStart : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_RefreshTokens_TokenHash",
                table: "RefreshTokens");

            migrationBuilder.AddColumn<int>(
                name: "AbandonedByUserId",
                table: "Matches",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "CreatorUserId",
                table: "Matches",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsCustomMatch",
                table: "Matches",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "StartErrorCode",
                table: "Matches",
                type: "text",
                nullable: true);

            migrationBuilder.Sql("""
                UPDATE "Matches" SET "IsCustomMatch" = TRUE WHERE "OwnerId" IS NOT NULL;
                UPDATE "Matches" SET "JoinCode" = NULL WHERE "Status" <> 'Pending';
                """);

            migrationBuilder.CreateIndex(
                name: "IX_RefreshTokens_TokenHash",
                table: "RefreshTokens",
                column: "TokenHash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Matches_AbandonedByUserId",
                table: "Matches",
                column: "AbandonedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Matches_CreatorUserId",
                table: "Matches",
                column: "CreatorUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Matches_JoinCode",
                table: "Matches",
                column: "JoinCode",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Matches_Users_AbandonedByUserId",
                table: "Matches",
                column: "AbandonedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Matches_Users_CreatorUserId",
                table: "Matches",
                column: "CreatorUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Matches_Users_AbandonedByUserId",
                table: "Matches");

            migrationBuilder.DropForeignKey(
                name: "FK_Matches_Users_CreatorUserId",
                table: "Matches");

            migrationBuilder.DropIndex(
                name: "IX_RefreshTokens_TokenHash",
                table: "RefreshTokens");

            migrationBuilder.DropIndex(
                name: "IX_Matches_AbandonedByUserId",
                table: "Matches");

            migrationBuilder.DropIndex(
                name: "IX_Matches_CreatorUserId",
                table: "Matches");

            migrationBuilder.DropIndex(
                name: "IX_Matches_JoinCode",
                table: "Matches");

            migrationBuilder.DropColumn(
                name: "AbandonedByUserId",
                table: "Matches");

            migrationBuilder.DropColumn(
                name: "CreatorUserId",
                table: "Matches");

            migrationBuilder.DropColumn(
                name: "IsCustomMatch",
                table: "Matches");

            migrationBuilder.DropColumn(
                name: "StartErrorCode",
                table: "Matches");

            migrationBuilder.CreateIndex(
                name: "IX_RefreshTokens_TokenHash",
                table: "RefreshTokens",
                column: "TokenHash");
        }
    }
}
