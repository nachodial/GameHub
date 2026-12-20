using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GameHub.Api.Migrations
{
    /// <inheritdoc />
    public partial class SeparateEngineVersion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "EngineVersion",
                table: "Matches",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "EngineVersion",
                table: "Games",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            // Antes se resolvía el motor con la versión que cada partida había guardado.
            migrationBuilder.Sql("""
                UPDATE "Games" SET "EngineVersion" = "Version";
                UPDATE "Matches" SET "EngineVersion" = "GameVersion";
                ALTER TABLE "Games" ALTER COLUMN "EngineVersion" DROP DEFAULT;
                ALTER TABLE "Matches" ALTER COLUMN "EngineVersion" DROP DEFAULT;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "EngineVersion",
                table: "Matches");

            migrationBuilder.DropColumn(
                name: "EngineVersion",
                table: "Games");
        }
    }
}
