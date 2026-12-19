using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UnderCover.Backend.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddClaimModelsUsed : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ModelsUsed",
                table: "Claims",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "[]");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ModelsUsed",
                table: "Claims");
        }
    }
}
