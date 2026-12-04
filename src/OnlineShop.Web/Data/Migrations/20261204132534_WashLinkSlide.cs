using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OnlineShop.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class WashLinkSlide : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<int>(
                name: "ProductId",
                table: "ProductSlides",
                type: "INTEGER",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "INTEGER");

            migrationBuilder.AddColumn<string>(
                name: "ButtonText",
                table: "ProductSlides",
                type: "TEXT",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LinkUrl",
                table: "ProductSlides",
                type: "TEXT",
                maxLength: 255,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Слайды без товара в старой схеме невозможны (товар обязателен).
            migrationBuilder.Sql("DELETE FROM \"ProductSlides\" WHERE \"ProductId\" IS NULL;");

            migrationBuilder.DropColumn(
                name: "ButtonText",
                table: "ProductSlides");

            migrationBuilder.DropColumn(
                name: "LinkUrl",
                table: "ProductSlides");

            migrationBuilder.AlterColumn<int>(
                name: "ProductId",
                table: "ProductSlides",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "INTEGER",
                oldNullable: true);
        }
    }
}
