using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OnlineShop.Web.Data.Migrations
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
                type: "INTEGER",
                nullable: false,
                defaultValue: false);
            // Хиты, которые раньше задавались словами в названии (HitProducts, ответ заказчицы 24.11.2026),
            // получают галочку «Хит»: на сайте после выкладки ничего не меняется.
            migrationBuilder.Sql("UPDATE \"Products\" SET \"IsHit\" = 1 WHERE \"Name\" LIKE '%MOTOR SHINE%' OR \"Name\" LIKE '%Motor shine%' OR \"Name\" LIKE '%motor shine%' OR \"Name\" LIKE '%TYRE BLACK%' OR \"Name\" LIKE '%Tyre black%' OR \"Name\" LIKE '%tyre black%' OR \"Name\" LIKE '%GLASS GLOSS%' OR \"Name\" LIKE '%Glass gloss%' OR \"Name\" LIKE '%glass gloss%' OR \"Name\" LIKE '%ЖИДКОЕ МЫЛО%' OR \"Name\" LIKE '%Жидкое мыло%' OR \"Name\" LIKE '%жидкое мыло%' OR \"Name\" LIKE '%АНТИЖИР%' OR \"Name\" LIKE '%Антижир%' OR \"Name\" LIKE '%антижир%' OR \"Name\" LIKE '%ПЯТНОВЫВОД%' OR \"Name\" LIKE '%Пятновывод%' OR \"Name\" LIKE '%пятновывод%';");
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
