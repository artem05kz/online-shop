using OnlineShop.Web.Models;

namespace OnlineShop.Web.Infrastructure;

/// <summary>
/// Мойка и услуги с 03.12.2026 лежат в базе и правятся в панели (<see cref="Services.WashCatalog"/>),
/// с 05.12.2026 там же правила записи (на сколько дней вперёд, за сколько часов, сколько ждём опоздавшего).
/// Здесь шаг сетки времени и то, с чем база заполнилась в первый раз.
/// </summary>
public static class CarWashes
{
    /// <summary>Шаг сетки времени, минуты.</summary>
    public const int SlotStep = 30;

    /// <summary>Сколько дней видит администратор в расписании, даже если клиентам открыто меньше.</summary>
    public const int AdminDays = 5;

    /// <summary>
    /// Мойка при первом заполнении базы (миграция WashInDatabase). Адрес, часы и телефон из 2ГИС,
    /// 4 места по ответу заказчицы. Дальше меняется только в панели.
    /// </summary>
    public static CarWash FirstWash() => new()
    {
        Id = 1, Key = "wash-1", Name = "Автомойка Grass", Address = "10-й микрорайон, 3/1",
        Opens = new(9, 0), Closes = new(21, 0), Boxes = 4,
        DaysAhead = 5, LeadHours = 2, LateMinutes = 15, // ответы заказчицы 24.11.2026
        Phone = "77757000888", MapUrl = "https://2gis.kz/aktau/firm/70000001109684189",
    };

    /// <summary>Услуги при первом заполнении базы. Цены условные: настоящий список заказчица пришлёт позже.</summary>
    public static WashService[] FirstServices() =>
    [
        new() { Id = 1, Key = "express", Name = "Экспресс-мойка", Text = "Кузов с пеной, ополаскивание, сушка", Minutes = 30, SortOrder = 1 },
        new() { Id = 2, Key = "complex", Name = "Комплексная мойка", Text = "Кузов, коврики, пылесос и протирка салона", Minutes = 60, SortOrder = 2 },
        new() { Id = 3, Key = "wax", Name = "Мойка с воском", Text = "Комплексная мойка и защитный воск для блеска", Minutes = 90, SortOrder = 3 },
        new() { Id = 4, Key = "interior", Name = "Химчистка салона", Text = "Сиденья, потолок, ковры и пластик", Minutes = 180, SortOrder = 4 },
    ];
}
