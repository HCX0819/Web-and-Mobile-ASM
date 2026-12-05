using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CondoCare.Migrations
{
    /// <inheritdoc />
    public partial class AddVisitorPhone : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "VisitorPhone",
                table: "VisitorPasses",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "VisitorPhone",
                table: "VisitorPasses");
        }
    }
}
