using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OnlineShop.Web.Data.PostgresMigrations
{
    /// <inheritdoc />
    public partial class WashSlideRow : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Слайд записи на мойку (04.12.2026): без товара, кнопка ведёт на /wash. Встаёт последним, порядок меняется в панели.
            // Картинка — вырезанная красная машина в пене на прозрачном фоне, лежит в картинках сайта (wwwroot/img/hero/wash.webp).
            // Отдельной миграцией: в SQLite таблица с необязательным товаром перестраивается в конце миграции WashLinkSlide.
            migrationBuilder.Sql("INSERT INTO \"ProductSlides\" (\"ProductId\", \"Script\", \"Title\", \"Text\", \"ImagePath\", \"BgColor\", \"ScriptColor\", \"SortOrder\", \"IsActive\", \"LinkUrl\", \"ButtonText\") " +
                "SELECT NULL, 'Мойка', 'Автомойка Grass', 'Запишитесь онлайн за минуту: выберите услугу и свободное время, без очереди.', '/img/hero/wash.webp', '#0f0f0f', '#e0190f', " +
                "COALESCE(MAX(\"SortOrder\"), 0) + 1, TRUE, '/wash', 'Записаться' FROM \"ProductSlides\";");

        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DELETE FROM \"ProductSlides\" WHERE \"LinkUrl\" = '/wash' AND \"ImagePath\" = '/img/hero/wash.webp';");

        }
    }
}
