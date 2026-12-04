using Microsoft.EntityFrameworkCore;
using OnlineShop.Web.Data;
using OnlineShop.Web.Infrastructure;
using OnlineShop.Web.Models;

namespace OnlineShop.Web.Services;

/// <summary>
/// Доставка по суммам из панели (05.12.2026, план, пункт 55). Читается из базы один раз за запрос,
/// как <see cref="WashCatalog"/>: правка в панели видна со следующего открытия страницы, без выкладки.
/// В страницах доступна как <c>Delivery</c> (подключена в _ViewImports).
/// </summary>
public class DeliveryRules(ShopDbContext db)
{
    private DeliverySettings? _settings;

    /// <summary>Строка из базы; если её почему-то нет, правило заказчицы от 28.11.2026.</summary>
    public DeliverySettings Settings => _settings ??= db.DeliverySettings.AsNoTracking().OrderBy(s => s.Id).FirstOrDefault()
        ?? DeliverySettings.First();

    /// <summary>Сумма товаров, от которой доставка по Актау бесплатная.</summary>
    public decimal CityMinimum => Settings.FreeFrom;

    /// <summary>Доставка по Актау, если товаров меньше.</summary>
    public decimal CitySmallOrderFee => Settings.CityFee;

    /// <summary>«500 ₸» для текстов.</summary>
    public string CitySmallOrderFeeText => Format.Money(CitySmallOrderFee);

    /// <summary>«7 000 ₸» для текстов.</summary>
    public string CityMinimumText => Format.Money(CityMinimum);

    /// <summary>Правило целиком: «500 ₸, от 7 000 ₸ бесплатно». Если доставка по Актау всегда бесплатная, просто «бесплатно».</summary>
    public string CityRule => CitySmallOrderFee == 0 || CityMinimum == 0
        ? Texts.Tr("бесплатно")
        : Texts.Tr("{0}, от {1} бесплатно", CitySmallOrderFeeText, CityMinimumText);

    /// <summary>Короткий текст условия для плиток и карточек: «бесплатно от 7 000 ₸».</summary>
    public string City => CitySmallOrderFee == 0 || CityMinimum == 0
        ? Texts.Tr("бесплатно")
        : Texts.Tr("бесплатно от {0}", CityMinimumText);

    /// <summary>По области: «от 10 000 ₸» (на казахском «10 000 ₸ бастап»).</summary>
    public string Region => Texts.From(Format.Money(Settings.RegionFrom));

    /// <summary>Доставка по Актау для такой суммы товаров (0, если бесплатно).</summary>
    public decimal CityFee(decimal goods) => goods >= CityMinimum ? 0m : CitySmallOrderFee;

    public bool IsCity(string? city) => DeliveryPrices.IsCity(city);

    /// <summary>Сколько записать в заказ при оформлении: самовывоз 0, Актау по правилу, область пусто (назовёт менеджер).</summary>
    public decimal? FeeFor(bool pickup, string? city, decimal goods) =>
        pickup ? 0m : IsCity(city) ? CityFee(goods) : null;
}
