using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OnlineShop.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class OrderDeliveryFee : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "DeliveryFee",
                table: "Orders",
                type: "INTEGER",
                nullable: true);

            // Самовывоз всегда бесплатный. Старые заказы по Актау остаются пустыми: сумму считает Order.DeliveryCost.
            migrationBuilder.Sql("UPDATE \"Orders\" SET \"DeliveryFee\" = 0 WHERE \"IsPickup\" = 1;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DeliveryFee",
                table: "Orders");
        }
    }
}
