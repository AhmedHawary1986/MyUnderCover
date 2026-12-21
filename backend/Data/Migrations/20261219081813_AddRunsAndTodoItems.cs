using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UnderCover.Backend.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddRunsAndTodoItems : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Cap",
                table: "ModelRuns",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "FinishedAt",
                table: "ModelRuns",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Status",
                table: "ModelRuns",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "finished");

            migrationBuilder.AddColumn<string>(
                name: "Summary",
                table: "ModelRuns",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "FailedAttempts",
                table: "Claims",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "TodoItems",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ModelRunId = table.Column<int>(type: "int", nullable: false),
                    Position = table.Column<int>(type: "int", nullable: false),
                    Text = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ClaimId = table.Column<string>(type: "nvarchar(450)", nullable: true),
                    Status = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TodoItems", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TodoItems_Claims_ClaimId",
                        column: x => x.ClaimId,
                        principalTable: "Claims",
                        principalColumn: "ClaimId",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_TodoItems_ModelRuns_ModelRunId",
                        column: x => x.ModelRunId,
                        principalTable: "ModelRuns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TodoItems_ClaimId",
                table: "TodoItems",
                column: "ClaimId");

            migrationBuilder.CreateIndex(
                name: "IX_TodoItems_ModelRunId_ClaimId",
                table: "TodoItems",
                columns: new[] { "ModelRunId", "ClaimId" },
                unique: true,
                filter: "[ClaimId] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TodoItems");

            migrationBuilder.DropColumn(
                name: "Cap",
                table: "ModelRuns");

            migrationBuilder.DropColumn(
                name: "FinishedAt",
                table: "ModelRuns");

            migrationBuilder.DropColumn(
                name: "Status",
                table: "ModelRuns");

            migrationBuilder.DropColumn(
                name: "Summary",
                table: "ModelRuns");

            migrationBuilder.DropColumn(
                name: "FailedAttempts",
                table: "Claims");
        }
    }
}
