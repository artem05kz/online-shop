namespace OnlineShop.Web.Infrastructure;

/// <summary>
/// Доставка. По Актау (уточнение заказчицы 28.11.2026): товары на 7 000 ₸ и больше, доставка бесплатная;
/// меньше, доставка 500 ₸ (товары на 5 500 ₸ → к оплате 6 000 ₸). До 28.11 было «доплата до 7 000 ₸», это неверно.
/// По Мангистауской области (Жанаозен, Шетпе, районы) — от 10 000 ₸, точную сумму называет менеджер.
/// С 26.11.2026 доставка записывается в заказ при оформлении (Order.DeliveryFee), и сумма к оплате везде одна:
/// на сайте, в панели, в Telegram, в письме и на листе печати (Order.ToPay, DeliveryPrices.Describe).
/// </summary>
public static class DeliveryPrices
{
    /// <summary>Сумма товаров, от которой доставка по Актау бесплатная.</summary>
    public const decimal CityMinimum = 7000m;

    /// <summary>Доставка по Актау, если товаров меньше чем на 7 000 ₸.</summary>
    public const decimal CitySmallOrderFee = 500m;

    /// <summary>«500 ₸» для текстов.</summary>
    public static string CitySmallOrderFeeText => Format.Money(CitySmallOrderFee);

    /// <summary>Правило целиком: «500 ₸, от 7 000 ₸ бесплатно».</summary>
    public static string CityRule => Texts.Tr("{0}, от {1} бесплатно", CitySmallOrderFeeText, CityMinimumText);

    /// <summary>«7 000 ₸» для текстов.</summary>
    public static string CityMinimumText => Format.Money(CityMinimum);

    /// <summary>Короткий текст условия для плиток и карточек.</summary>
    public static string City => Texts.Tr("бесплатно от {0}", CityMinimumText);

    public const string Region = "от 10 000 ₸";

    /// <summary>Доставка по Актау: 500 ₸, от 7 000 ₸ бесплатно (0).</summary>
    public static decimal CityFee(decimal goods) => goods >= CityMinimum ? 0m : CitySmallOrderFee;

    /// <summary>Город доставки — Актау (тогда цена известна заранее). Пусто тоже считаем Актау: это значение по умолчанию.</summary>
    public static bool IsCity(string? city) =>
        string.IsNullOrWhiteSpace(city) || city.Contains("актау", StringComparison.OrdinalIgnoreCase) || city.Contains("aktau", StringComparison.OrdinalIgnoreCase);

    /// <summary>Сколько записать в заказ при оформлении: самовывоз 0, Актау по правилу, область пусто (назовёт менеджер).</summary>
    public static decimal? FeeFor(bool pickup, string? city, decimal goods) =>
        pickup ? 0m : IsCity(city) ? CityFee(goods) : null;

    /// <summary>Доставка словами, одинаково везде: «бесплатно», «500 ₸», «от 10 000 ₸, точную сумму назовёт менеджер».</summary>
    public static string Describe(Models.Order order) => order.DeliveryCost switch
    {
        null => $"{Region}, точную сумму назовёт менеджер",
        0m => order.IsPickup ? "самовывоз, бесплатно" : "бесплатно",
        var fee => Format.Money(fee.Value),
    };
}
