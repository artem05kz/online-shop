using Microsoft.EntityFrameworkCore;
using OnlineShop.Web.Data;
using OnlineShop.Web.Models;

namespace OnlineShop.Web.Services;

/// <summary>
/// Мойки и услуги из базы (03.12.2026, план, пункт 46). Читаются один раз за запрос: правка в панели
/// видна на сайте со следующего открытия страницы, без перезапуска и выкладки.
/// Таблицы маленькие (одна мойка, несколько услуг), поэтому читаем целиком.
/// </summary>
public class WashCatalog(ShopDbContext db)
{
    private List<CarWash>? _washes;
    private List<WashService>? _services;

    public IReadOnlyList<CarWash> Washes => _washes ??= db.CarWashes.AsNoTracking().OrderBy(w => w.Id).ToList();

    /// <summary>Все услуги, вместе со скрытыми: нужны, чтобы открыть старую запись.</summary>
    public IReadOnlyList<WashService> AllServices =>
        _services ??= db.WashServices.AsNoTracking().OrderBy(s => s.SortOrder).ThenBy(s => s.Id).ToList();

    /// <summary>Услуги, которые можно выбрать сейчас.</summary>
    public IReadOnlyList<WashService> Services => AllServices.Where(s => s.IsActive).ToList();

    /// <summary>Мойка по умолчанию. Мойку из базы не удаляют, поэтому она есть всегда.</summary>
    public CarWash Main => Washes[0];

    public CarWash? Find(string? key) => Washes.FirstOrDefault(w => w.Key == key);

    /// <summary>Услуга, которую можно выбрать (скрытая не находится).</summary>
    public WashService? FindService(string? key) => Services.FirstOrDefault(s => s.Key == key);

    /// <summary>Любая услуга по коду, в том числе скрытая: для правки уже сделанной записи.</summary>
    public WashService? FindAnyService(string? key) => AllServices.FirstOrDefault(s => s.Key == key);
}
