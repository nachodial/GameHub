namespace GameHub.Tests.Infrastructure.ConnectFourV2;

using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

[DbContext(typeof(MoveHistoryContext))]
[Migration("20261230120000_CreateMoveHistory")]
public sealed class CreateMoveHistory : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(MoveHistoryContext.Schema);
        migrationBuilder.CreateTable(
            name: "instances",
            schema: MoveHistoryContext.Schema,
            columns: table => new
            {
                MatchId = table.Column<int>(nullable: false),
                Columns = table.Column<int[]>(type: "integer[]", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_instances", row => row.MatchId);
                table.ForeignKey("FK_instances_Matches_MatchId", row => row.MatchId,
                    "Matches", "Id", onDelete: ReferentialAction.Cascade);
            });
    }

    protected override void Down(MigrationBuilder migrationBuilder)
        => migrationBuilder.DropTable("instances", MoveHistoryContext.Schema);
}
