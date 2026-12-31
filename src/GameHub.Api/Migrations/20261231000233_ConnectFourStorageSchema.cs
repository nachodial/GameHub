using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GameHub.Api.Migrations
{
    /// <inheritdoc />
    public partial class ConnectFourStorageSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ConnectFourInstances_Matches_MatchId",
                table: "ConnectFourInstances");

            migrationBuilder.DropPrimaryKey(
                name: "PK_ConnectFourInstances",
                table: "ConnectFourInstances");

            migrationBuilder.EnsureSchema(
                name: "connect_four_s1");

            migrationBuilder.RenameTable(
                name: "ConnectFourInstances",
                newName: "instances",
                newSchema: "connect_four_s1");

            migrationBuilder.AddPrimaryKey(
                name: "PK_instances",
                schema: "connect_four_s1",
                table: "instances",
                column: "MatchId");

            migrationBuilder.AddForeignKey(
                name: "FK_instances_Matches_MatchId",
                schema: "connect_four_s1",
                table: "instances",
                column: "MatchId",
                principalTable: "Matches",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_instances_Matches_MatchId",
                schema: "connect_four_s1",
                table: "instances");

            migrationBuilder.DropPrimaryKey(
                name: "PK_instances",
                schema: "connect_four_s1",
                table: "instances");

            migrationBuilder.RenameTable(
                name: "instances",
                schema: "connect_four_s1",
                newName: "ConnectFourInstances",
                newSchema: "public");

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
    }
}
