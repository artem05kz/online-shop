using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OnlineShop.Web.Data.Migrations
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
            // Счётчик AUTOINCREMENT в SQLite живёт в sqlite_sequence; строки для таблицы нет, пока не было ни одного заказа.
            migrationBuilder.Sql("INSERT INTO sqlite_sequence (name, seq) SELECT 'Orders', 0 WHERE NOT EXISTS (SELECT 1 FROM sqlite_sequence WHERE name = 'Orders');");
            migrationBuilder.Sql("UPDATE sqlite_sequence SET seq = 1000 WHERE name = 'Orders' AND seq < 1000;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Счётчик назад не опускаем: номера после 1000 уже могли быть выданы.
        }
    }
}
