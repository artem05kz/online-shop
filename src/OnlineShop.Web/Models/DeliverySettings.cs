namespace OnlineShop.Web.Models;

/// <summary>
/// Суммы доставки (05.12.2026, план, пункт 55): раньше были в коде (DeliveryPrices), теперь в базе
/// и правятся в панели, раздел «Доставка». Одна строка с Id = 1. Суммы в целых тенге.
/// Уже оформленные заказы хранят свою доставку (Order.DeliveryFee), правка их не меняет.
/// </summary>
public class DeliverySettings
{
    public int Id { get; set; }

    /// <summary>Доставка по Актау, если товаров меньше чем на <see cref="FreeFrom"/>.</summary>
    public int CityFee { get; set; }

    /// <summary>С этой суммы товаров доставка по Актау бесплатная.</summary>
    public int FreeFrom { get; set; }

    /// <summary>По области «от» этой суммы; точную сумму называет менеджер.</summary>
    public int RegionFrom { get; set; }

    /// <summary>С чем база заполнилась в первый раз: правило заказчицы от 28.11.2026.</summary>
    public static DeliverySettings First() => new() { Id = 1, CityFee = 500, FreeFrom = 7000, RegionFrom = 10000 };
}
