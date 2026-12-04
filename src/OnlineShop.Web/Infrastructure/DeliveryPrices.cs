namespace OnlineShop.Web.Infrastructure;

/// <summary>
/// Доставка: то, что не зависит от сумм в панели. Сами суммы (по Актау 500 ₸, бесплатно от 7 000 ₸,
/// по области от 10 000 ₸) с 05.12.2026 лежат в базе и правятся в панели, раздел «Доставка»
/// (<see cref="Services.DeliveryRules"/>, в страницах <c>Delivery</c>).
/// С 26.11.2026 доставка записывается в заказ при оформлении (Order.DeliveryFee), и сумма к оплате везде одна:
/// на сайте, в панели, в Telegram, в письме и на листе печати (Order.ToPay, Describe).
/// </summary>
public static class DeliveryPrices
{
    /// <summary>
    /// Правило для старых заказов (до 26.11.2026), в которых доставка не записана: по нему они считались,
    /// когда их оформили. Новые заказы хранят свою сумму, и правка в панели их не меняет.
    /// </summary>
    public const decimal OldCityMinimum = 7000m;
    public const decimal OldCitySmallOrderFee = 500m;

    /// <summary>Доставка старого заказа по Актау без записанной суммы.</summary>
    public static decimal OldCityFee(decimal goods) => goods >= OldCityMinimum ? 0m : OldCitySmallOrderFee;

    /// <summary>Город доставки — Актау (тогда цена известна заранее). Пусто тоже считаем Актау: это значение по умолчанию.</summary>
    public static bool IsCity(string? city) =>
        string.IsNullOrWhiteSpace(city) || city.Contains("актау", StringComparison.OrdinalIgnoreCase) || city.Contains("aktau", StringComparison.OrdinalIgnoreCase);

    /// <summary>Доставка словами, одинаково везде: «бесплатно», «500 ₸», «по области, точную сумму назовёт менеджер».</summary>
    public static string Describe(Models.Order order) => order.DeliveryCost switch
    {
        null => "по области, точную сумму назовёт менеджер",
        0m => order.IsPickup ? "самовывоз, бесплатно" : "бесплатно",
        var fee => Format.Money(fee.Value),
    };
}
