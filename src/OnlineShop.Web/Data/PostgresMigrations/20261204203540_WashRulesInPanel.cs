using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OnlineShop.Web.Data.PostgresMigrations
{
    /// <inheritdoc />
    public partial class WashRulesInPanel : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "DaysAhead",
                table: "CarWashes",
                type: "integer",
                nullable: false,
                defaultValue: 5);

            migrationBuilder.AddColumn<int>(
                name: "LateMinutes",
                table: "CarWashes",
                type: "integer",
                nullable: false,
                defaultValue: 15);

            migrationBuilder.AddColumn<int>(
                name: "LeadHours",
                table: "CarWashes",
                type: "integer",
                nullable: false,
                defaultValue: 2);

            migrationBuilder.UpdateData(
                table: "CarWashes",
                keyColumn: "Id",
                keyValue: 1,
                columns: new[] { "DaysAhead", "LateMinutes", "LeadHours" },
                values: new object[] { 5, 15, 2 });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DaysAhead",
                table: "CarWashes");

            migrationBuilder.DropColumn(
                name: "LateMinutes",
                table: "CarWashes");

            migrationBuilder.DropColumn(
                name: "LeadHours",
                table: "CarWashes");
        }
    }
}
