using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OnlineShop.Web.Data.PostgresMigrations
{
    /// <summary>
    /// 02.12.2026: номера заказов с 1001, а не с 1. «Заказ №3» в письме и в Telegram выдаёт, что магазин
    /// только открылся и заказов мало. Счётчик поднимается до 1000, уже оформленные заказы номера не меняют.
    /// Число записано здесь, а не взято из Order.FirstNumber: миграция должна делать то же, что в день написания.
    /// </summary>
    public partial class OrderNumbersFrom1001 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("SELECT setval(pg_get_serial_sequence('\"Orders\"', 'Id'), GREATEST(1000, COALESCE((SELECT MAX(\"Id\") FROM \"Orders\"), 0)));");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Счётчик назад не опускаем: номера после 1000 уже могли быть выданы.
        }
    }
}
