using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UnderCover.Backend.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddClaimModelCost : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "ModelCost",
                table: "Claims",
                type: "decimal(18,10)",
                precision: 18,
                scale: 10,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ModelCost",
                table: "Claims");
        }
    }
}
