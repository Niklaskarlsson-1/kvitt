using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Kvitt.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class FindingLine : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Line",
                table: "FindingRow",
                type: "integer",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Line",
                table: "FindingRow");
        }
    }
}
