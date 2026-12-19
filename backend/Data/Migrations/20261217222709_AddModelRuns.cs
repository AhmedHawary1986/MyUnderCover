using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UnderCover.Backend.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddModelRuns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "ModelDurationMs",
                table: "Claims",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ModelRunId",
                table: "Claims",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ModelRuns",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Model = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    StartedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    TotalCost = table.Column<decimal>(type: "decimal(18,10)", precision: 18, scale: 10, nullable: false),
                    TotalDurationMs = table.Column<long>(type: "bigint", nullable: false),
                    DecidedClaims = table.Column<int>(type: "int", nullable: false),
                    CorrectClaims = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ModelRuns", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Claims_ModelRunId",
                table: "Claims",
                column: "ModelRunId");

            migrationBuilder.AddForeignKey(
                name: "FK_Claims_ModelRuns_ModelRunId",
                table: "Claims",
                column: "ModelRunId",
                principalTable: "ModelRuns",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Claims_ModelRuns_ModelRunId",
                table: "Claims");

            migrationBuilder.DropTable(
                name: "ModelRuns");

            migrationBuilder.DropIndex(
                name: "IX_Claims_ModelRunId",
                table: "Claims");

            migrationBuilder.DropColumn(
                name: "ModelDurationMs",
                table: "Claims");

            migrationBuilder.DropColumn(
                name: "ModelRunId",
                table: "Claims");
        }
    }
}
