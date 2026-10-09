using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GameHub.Api.Migrations
{
    /// <inheritdoc />
    public partial class FixConfigurationValidationModel : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ConnectFourInstance_Matches_MatchId",
                table: "ConnectFourInstance");

            migrationBuilder.DropPrimaryKey(
                name: "PK_ConnectFourInstance",
                table: "ConnectFourInstance");

            migrationBuilder.RenameTable(
                name: "ConnectFourInstance",
                newName: "ConnectFourInstances");

            migrationBuilder.AddPrimaryKey(
                name: "PK_ConnectFourInstances",
                table: "ConnectFourInstances",
                column: "MatchId");

            migrationBuilder.AddForeignKey(
                name: "FK_ConnectFourInstances_Matches_MatchId",
                table: "ConnectFourInstances",
                column: "MatchId",
                principalTable: "Matches",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ConnectFourInstances_Matches_MatchId",
                table: "ConnectFourInstances");

            migrationBuilder.DropPrimaryKey(
                name: "PK_ConnectFourInstances",
                table: "ConnectFourInstances");

            migrationBuilder.RenameTable(
                name: "ConnectFourInstances",
                newName: "ConnectFourInstance");

            migrationBuilder.AddPrimaryKey(
                name: "PK_ConnectFourInstance",
                table: "ConnectFourInstance",
                column: "MatchId");

            migrationBuilder.AddForeignKey(
                name: "FK_ConnectFourInstance_Matches_MatchId",
                table: "ConnectFourInstance",
                column: "MatchId",
                principalTable: "Matches",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
