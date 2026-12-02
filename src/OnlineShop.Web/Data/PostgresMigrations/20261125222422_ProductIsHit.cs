using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OnlineShop.Web.Data.PostgresMigrations
{
    /// <inheritdoc />
    public partial class ProductIsHit : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsHit",
                table: "Products",
                type: "boolean",
                nullable: false,
                defaultValue: false);
            // Хиты, которые раньше задавались словами в названии (HitProducts, ответ заказчицы 24.11.2026),
            // получают галочку «Хит»: на сайте после выкладки ничего не меняется.
            migrationBuilder.Sql("UPDATE \"Products\" SET \"IsHit\" = TRUE WHERE \"Name\" ILIKE '%MOTOR SHINE%' OR \"Name\" ILIKE '%TYRE BLACK%' OR \"Name\" ILIKE '%GLASS GLOSS%' OR \"Name\" ILIKE '%жидкое мыло%' OR \"Name\" ILIKE '%антижир%' OR \"Name\" ILIKE '%пятновывод%';");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "IsHit",
                table: "Products");
        }
    }
}
