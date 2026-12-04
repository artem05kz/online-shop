using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace OnlineShop.Web.Data.PostgresMigrations
{
    /// <inheritdoc />
    public partial class HomeSectionsInDatabase : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "HomeSections",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Key = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Title = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    Color = table.Column<string>(type: "character varying(7)", maxLength: 7, nullable: false),
                    Image = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    SortOrder = table.Column<int>(type: "integer", nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HomeSections", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "HomeSectionCategories",
                columns: table => new
                {
                    HomeSectionId = table.Column<int>(type: "integer", nullable: false),
                    CategoryId = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HomeSectionCategories", x => new { x.HomeSectionId, x.CategoryId });
                    table.ForeignKey(
                        name: "FK_HomeSectionCategories_Categories_CategoryId",
                        column: x => x.CategoryId,
                        principalTable: "Categories",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_HomeSectionCategories_HomeSections_HomeSectionId",
                        column: x => x.HomeSectionId,
                        principalTable: "HomeSections",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "HomeSections",
                columns: new[] { "Id", "Color", "Image", "IsActive", "Key", "SortOrder", "Title" },
                values: new object[,]
                {
                    { 1, "#2E9BE0", "laundry.webp", true, "laundry", 1, "Для стирки" },
                    { 2, "#36B37E", "cleaning.webp", true, "cleaning", 2, "Для уборки" },
                    { 3, "#F08A24", "home.webp", true, "home", 3, "Для дома" },
                    { 4, "#E8579E", "hygiene.webp", true, "hygiene", 4, "Для гигиены" },
                    { 5, "#33332F", "car.webp", true, "car", 5, "Для авто" },
                    { 6, "#7B61E8", "pro.webp", true, "pro", 6, "Для бизнеса" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_HomeSectionCategories_CategoryId",
                table: "HomeSectionCategories",
                column: "CategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_HomeSections_Key",
                table: "HomeSections",
                column: "Key",
                unique: true);

            // Строки 1-6 вставлены с номерами: счётчик сдвигаем, иначе первый новый раздел из панели получил бы номер 1.
            migrationBuilder.Sql("""SELECT setval(pg_get_serial_sequence('"HomeSections"', 'Id'), (SELECT MAX("Id") FROM "HomeSections"));""");

            // Категории по разделам один раз, по тем же словам, что сайт проверял до 05.12 (Infrastructure/HomeSections.cs).
            // Варианты с большой и маленькой буквы: LIKE в SQLite не сравнивает русские буквы без учёта регистра.
            migrationBuilder.Sql("""INSERT INTO "HomeSectionCategories" ("HomeSectionId", "CategoryId") SELECT DISTINCT 1, c."Id" FROM "Categories" c WHERE c."Name" LIKE '%Для стирки%' OR c."Name" LIKE '%для стирки%' OR c."Name" LIKE '%Пятновыводител%' OR c."Name" LIKE '%пятновыводител%';""");
            migrationBuilder.Sql("""INSERT INTO "HomeSectionCategories" ("HomeSectionId", "CategoryId") SELECT DISTINCT 2, c."Id" FROM "Categories" c WHERE c."Name" LIKE '%Очиститель стекол%' OR c."Name" LIKE '%очиститель стекол%' OR c."Name" LIKE '%Мытья пола%' OR c."Name" LIKE '%мытья пола%' OR c."Name" LIKE '%Ковров%' OR c."Name" LIKE '%ковров%' OR c."Name" LIKE '%Универсальн%' OR c."Name" LIKE '%универсальн%' OR c."Name" LIKE '%Сантехники%' OR c."Name" LIKE '%сантехники%' OR c."Name" LIKE '%Обезжиривания%' OR c."Name" LIKE '%обезжиривания%';""");
            migrationBuilder.Sql("""INSERT INTO "HomeSectionCategories" ("HomeSectionId", "CategoryId") SELECT DISTINCT 3, c."Id" FROM "Categories" c WHERE c."Name" LIKE '%Посудомоечных%' OR c."Name" LIKE '%посудомоечных%' OR c."Name" LIKE '%Мытья посуды%' OR c."Name" LIKE '%мытья посуды%' OR c."Name" LIKE '%Освежитель%' OR c."Name" LIKE '%освежитель%';""");
            migrationBuilder.Sql("""INSERT INTO "HomeSectionCategories" ("HomeSectionId", "CategoryId") SELECT DISTINCT 4, c."Id" FROM "Categories" c WHERE c."Name" LIKE '%Мыло%' OR c."Name" LIKE '%мыло%';""");
            migrationBuilder.Sql("""INSERT INTO "HomeSectionCategories" ("HomeSectionId", "CategoryId") SELECT DISTINCT 5, c."Id" FROM "Categories" c WHERE c."Name" LIKE '%Ручной мойки%' OR c."Name" LIKE '%ручной мойки%' OR c."Name" LIKE '%Воски%' OR c."Name" LIKE '%воски%' OR c."Name" LIKE '%Очистители и полироли%' OR c."Name" LIKE '%очистители и полироли%';""");
            migrationBuilder.Sql("""INSERT INTO "HomeSectionCategories" ("HomeSectionId", "CategoryId") SELECT DISTINCT 6, c."Id" FROM "Categories" c WHERE c."Name" LIKE '%Бесконтактной%' OR c."Name" LIKE '%бесконтактной%' OR c."Name" LIKE '%Самообслуживания%' OR c."Name" LIKE '%самообслуживания%' OR c."Name" LIKE '%Коммерческого%' OR c."Name" LIKE '%коммерческого%' OR c."Name" LIKE '%Индустриальн%' OR c."Name" LIKE '%индустриальн%' OR c."Name" LIKE '%После ремонта%' OR c."Name" LIKE '%после ремонта%' OR c."Name" LIKE '%Ковровых покрытий%' OR c."Name" LIKE '%ковровых покрытий%' OR c."Name" LIKE '%Универсальные средства%' OR c."Name" LIKE '%универсальные средства%' OR c."Name" LIKE '%Мытья пола%' OR c."Name" LIKE '%мытья пола%';""");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "HomeSectionCategories");

            migrationBuilder.DropTable(
                name: "HomeSections");
        }
    }
}
