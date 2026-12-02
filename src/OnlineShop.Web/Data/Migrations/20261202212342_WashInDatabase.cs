using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace OnlineShop.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class WashInDatabase : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CarWashes",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Key = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Address = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    Opens = table.Column<TimeOnly>(type: "TEXT", nullable: false),
                    Closes = table.Column<TimeOnly>(type: "TEXT", nullable: false),
                    Boxes = table.Column<int>(type: "INTEGER", nullable: false),
                    Phone = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    MapUrl = table.Column<string>(type: "TEXT", maxLength: 500, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CarWashes", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "WashServices",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Key = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Text = table.Column<string>(type: "TEXT", maxLength: 300, nullable: false),
                    Minutes = table.Column<int>(type: "INTEGER", nullable: false),
                    PriceFrom = table.Column<long>(type: "INTEGER", nullable: true),
                    SortOrder = table.Column<int>(type: "INTEGER", nullable: false),
                    IsActive = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WashServices", x => x.Id);
                });

            migrationBuilder.InsertData(
                table: "CarWashes",
                columns: new[] { "Id", "Address", "Boxes", "Closes", "Key", "MapUrl", "Name", "Opens", "Phone" },
                values: new object[] { 1, "10-й микрорайон, 3/1", 4, new TimeOnly(21, 0, 0), "wash-1", "https://2gis.kz/aktau/firm/70000001109684189", "Автомойка Grass", new TimeOnly(9, 0, 0), "77757000888" });

            migrationBuilder.InsertData(
                table: "WashServices",
                columns: new[] { "Id", "IsActive", "Key", "Minutes", "Name", "PriceFrom", "SortOrder", "Text" },
                values: new object[,]
                {
                    { 1, true, "express", 30, "Экспресс-мойка", null, 1, "Кузов с пеной, ополаскивание, сушка" },
                    { 2, true, "complex", 60, "Комплексная мойка", null, 2, "Кузов, коврики, пылесос и протирка салона" },
                    { 3, true, "wax", 90, "Мойка с воском", null, 3, "Комплексная мойка и защитный воск для блеска" },
                    { 4, true, "interior", 180, "Химчистка салона", null, 4, "Сиденья, потолок, ковры и пластик" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_CarWashes_Key",
                table: "CarWashes",
                column: "Key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WashServices_Key",
                table: "WashServices",
                column: "Key",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CarWashes");

            migrationBuilder.DropTable(
                name: "WashServices");
        }
    }
}
